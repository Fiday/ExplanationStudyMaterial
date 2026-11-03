"""Independent repeated API requests with a durable journal and frozen run inputs."""
from __future__ import annotations
import argparse
import csv
import importlib.metadata
import json
import os
import sys
import time
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from typing import Any
from . import __version__
from .analysis import print_summary, summarize, write_reports
from .common import ROOT, append_jsonl, digest, get, object_dict, read_jsonl, write_csv, write_json
from .sampling import SELECTED_FIELDS, load_prompts, load_selection, resolve_input_files, select_prompts

DEFAULTS: dict[str, Any] = {
    "input": ["inputs/expl"], "file_pattern": "*explanations.csv", "no_recursive": False,
    "model": "gpt-5-mini", "n": 20, "m": 10, "selection": "random", "sampling_mode": "file",
    "balance_original_type": False, "only_original_type": "", "seed": 42, "temperature": None,
    "reasoning_effort": "minimal", "max_output_tokens": 3000, "sleep": 0.0,
    "timeout": 180.0, "sdk_max_retries": 0, "system_prompt_file": "prompts/system_prompt_legacy_v3.txt",
    "output_format": "json-schema", "stop_on_error": True,
}
RAW_FIELDS = [
    "selection_order", "prompt_id", "global_row_index", "source_file", "source_file_index", "source_row_index",
    "incidentId", "run_index", "model", "returned_model", "temperature", "reasoning_effort", "original_type", "started_at_utc",
    "status", "predicted_type", "is_audio", "matches_original", "output_input", "output_instructions", "output_reasoning",
    "error", "debug_file", "response_file", "response_id", "request_id", "prompt_sha256", "system_prompt_sha256",
    "input_tokens", "output_tokens", "reasoning_tokens", "cached_input_tokens", "elapsed_seconds", "decision_warning",
]
SCHEMA = {
    "type": "object",
    "properties": {"input": {"type": "string"}, "instructions": {"type": "string"}, "type": {"type": "string", "enum": ["Audio", "Text"]}, "reasoning": {"type": "string"}},
    "required": ["input", "instructions", "type", "reasoning"], "additionalProperties": False,
}


def now() -> str:
    return datetime.now(timezone.utc).isoformat()


def default_output() -> Path:
    return Path("results") / ("run_" + datetime.now().strftime("%Y%m%d_%H%M%S_%f"))


def validate_settings(settings: dict[str, Any]) -> None:
    if not settings["model"] or not isinstance(settings["model"], str):
        raise ValueError("model must be a nonempty string")
    for name in ("n", "m", "max_output_tokens", "seed", "sdk_max_retries"):
        if type(settings[name]) is not int:
            raise ValueError(f"{name} must be an integer")
    if settings["n"] <= 0 or settings["m"] < 0 or settings["max_output_tokens"] <= 0 or settings["sdk_max_retries"] < 0:
        raise ValueError("n and max_output_tokens must be positive; m and sdk_max_retries must be nonnegative")
    if settings["timeout"] <= 0 or settings["sleep"] < 0:
        raise ValueError("timeout must be positive and sleep must be nonnegative")
    if not isinstance(settings["input"], list) or not all(isinstance(path, str) for path in settings["input"]):
        raise ValueError("config.input must be a JSON array of paths")
    choices = {"selection": {"random", "first"}, "sampling_mode": {"file", "row"}, "only_original_type": {"", "Audio", "Text"}, "reasoning_effort": {"default", "minimal", "low", "medium", "high", "none"}, "output_format": {"json-schema", "json-object", "text"}}
    for name, options in choices.items():
        if settings[name] not in options:
            raise ValueError(f"Invalid {name}: {settings[name]!r}")
    temp = settings["temperature"]
    if temp is not None and (not isinstance(temp, (float, int)) or not 0 <= temp <= 2):
        raise ValueError("temperature must be null or a number from 0 to 2")
    older_gpt5 = any(settings["model"] == base or settings["model"].startswith(base + "-2025-") for base in ("gpt-5", "gpt-5-mini", "gpt-5-nano"))
    if older_gpt5 and temp is not None:
        raise ValueError("GPT-5 / GPT-5-mini / GPT-5-nano do not support custom temperature on the official API. Omit --temperature and set temperature to null in config.json. No parameter is silently discarded.")
    if older_gpt5 and settings["reasoning_effort"] == "none":
        raise ValueError("Older GPT-5 models support minimal/low/medium/high, not none; use default to omit the setting.")


def request_kwargs(settings: dict[str, Any], system_prompt: str, user_prompt: str) -> dict[str, Any]:
    kwargs: dict[str, Any] = {
        "model": settings["model"],
        "input": [{"role": "system", "content": system_prompt}, {"role": "user", "content": user_prompt}],
        "store": False, "max_output_tokens": settings["max_output_tokens"],
    }
    if settings["output_format"] == "json-schema":
        kwargs["text"] = {"format": {"type": "json_schema", "name": "explanation_response", "schema": SCHEMA, "strict": True}}
    elif settings["output_format"] == "json-object":
        kwargs["text"] = {"format": {"type": "json_object"}}
    if settings["reasoning_effort"] != "default":
        kwargs["reasoning"] = {"effort": settings["reasoning_effort"]}
    if settings["temperature"] is not None:
        kwargs["temperature"] = settings["temperature"]
    # Deliberately no previous_response_id, conversation, API seed or accumulated outputs.
    return kwargs


def extract_text(response: Any) -> str:
    direct = get(response, "output_text", "")
    if direct:
        return str(direct)
    parts = []
    for item in get(response, "output", []) or []:
        for content in get(item, "content", []) or []:
            if get(content, "type") == "refusal":
                raise ValueError(f"Model refusal: {get(content, 'refusal', '')}")
            if get(content, "type") in ("output_text", "text"):
                parts.append(str(get(content, "text", "")))
    return "".join(parts)


def parse_response(response: Any) -> dict[str, str]:
    status = get(response, "status")
    if status != "completed":
        raise ValueError(f"Response status={status}; incomplete_details={get(response, 'incomplete_details')!r}")
    raw = extract_text(response)
    if not raw.strip():
        raise ValueError("Response completed with no output text; inspect the saved response JSON.")
    parsed = json.loads(raw)
    if not isinstance(parsed, dict) or set(parsed) != set(SCHEMA["required"]):
        raise ValueError("JSON must contain exactly input, instructions, type, reasoning")
    if any(not isinstance(value, str) for value in parsed.values()) or parsed["type"] not in ("Audio", "Text"):
        raise ValueError("All four fields must be strings and type must be exactly Audio or Text")
    return parsed


def load_local_env() -> None:
    """Read only project-local API-key settings, never arbitrary dotenv commands."""
    path = ROOT / ".env"
    if path.is_file():
        for line in path.read_text(encoding="utf-8-sig").splitlines():
            text = line.strip()
            if not text or text.startswith("#"):
                continue
            if "=" not in text:
                continue
            key, value = text.split("=", 1)
            key, value = key.strip(), value.strip().strip('"').strip("'")
            if key in ("OPENAI_API_KEY", "OPENAI_API_KEY_FILE") and value:
                os.environ.setdefault(key, value)
    if not os.environ.get("OPENAI_API_KEY") and os.environ.get("OPENAI_API_KEY_FILE"):
        key_file = Path(os.environ["OPENAI_API_KEY_FILE"]).expanduser()
        value = key_file.read_text(encoding="utf-8-sig").strip()
        if value.startswith("OPENAI_API_KEY="):
            value = value.split("=", 1)[1].strip().strip('"').strip("'")
        if "\n" in value or not value:
            raise ValueError("API key file must contain one raw key or one OPENAI_API_KEY=... line.")
        os.environ["OPENAI_API_KEY"] = value


def make_client(settings: dict[str, Any]) -> Any:
    load_local_env()
    key = os.environ.get("OPENAI_API_KEY", "")
    if not key or key.startswith("YOUR_"):
        raise RuntimeError("No local API key configured. Use an existing key or the secure OpenAI key setup, then configure the local environment. Dry-run, analysis and export need no key.")
    try:
        from openai import OpenAI
    except ImportError as exc:
        raise RuntimeError("OpenAI SDK missing. Run Setup.cmd (or pip install -r requirements.txt).") from exc
    # Explicit official endpoint prevents silently using a gateway from the environment.
    return OpenAI(api_key=key, base_url="https://api.openai.com/v1", timeout=settings["timeout"], max_retries=settings["sdk_max_retries"])


def sanitized_error(exc: BaseException) -> str:
    text = f"{type(exc).__name__}: {exc}"
    key = os.environ.get("OPENAI_API_KEY")
    return text.replace(key, "[REDACTED]") if key else text


def execute(selected: list[dict[str, Any]], settings: dict[str, Any], system_prompt: str,
            output_dir: Path, metadata: dict[str, Any], client: Any,
            previous: list[dict[str, Any]] | None = None) -> int:
    try:
        sdk_version = importlib.metadata.version("openai")
    except importlib.metadata.PackageNotFoundError:
        sdk_version = "not installed (offline/mock execution)"
    metadata.setdefault("executions", []).append({
        "started_at_utc": now(), "python_version": sys.version,
        "openai_sdk_version": sdk_version, "previous_recorded_attempts": len(previous or []),
    })
    rows = list(previous or [])
    done = {(str(row["prompt_id"]), int(row["run_index"])) for row in rows}
    if len(done) != len(rows):
        raise ValueError("Duplicate journal entries; refusing to resume.")
    allowed = {(str(row["prompt_id"]), number) for row in selected for number in range(1, settings["n"] + 1)}
    if not done.issubset(allowed):
        raise ValueError("Journal contains attempts not belonging to the frozen selection/settings.")
    write_csv(output_dir / "raw_runs.csv", rows, RAW_FIELDS)
    interrupted = False
    stopped = False
    (output_dir / "responses").mkdir(exist_ok=True)
    try:
        with (output_dir / "raw_runs.csv").open("a", encoding="utf-8", newline="") as handle:
            writer = csv.DictWriter(handle, fieldnames=RAW_FIELDS, extrasaction="ignore")
            for order, prompt in enumerate(selected, 1):
                for number in range(1, settings["n"] + 1):
                    if (str(prompt["prompt_id"]), number) in done:
                        continue
                    row = {field: prompt.get(field, "") for field in RAW_FIELDS[:7]}
                    row.update(run_index=number, model=settings["model"], temperature=settings["temperature"], reasoning_effort=settings["reasoning_effort"],
                               original_type=prompt["original_type"], started_at_utc=now(), prompt_sha256=prompt["prompt_sha256"], system_prompt_sha256=digest(system_prompt))
                    start = time.monotonic()
                    response = None
                    response_path = output_dir / "responses" / f"prompt_{order:04d}_run_{number:04d}.json"
                    try:
                        response = client.responses.create(**request_kwargs(settings, system_prompt, prompt["userPrompt"]))
                        # Store response object only, never request headers, client objects or keys.
                        write_json(response_path, object_dict(response))
                        row["response_file"] = str(response_path.relative_to(output_dir))
                        row["response_id"] = get(response, "id", "")
                        row["request_id"] = get(response, "_request_id", "")
                        row["returned_model"] = get(response, "model", "")
                        usage = get(response, "usage", {}) or {}
                        row.update(input_tokens=get(usage, "input_tokens", ""), output_tokens=get(usage, "output_tokens", ""),
                                   reasoning_tokens=get(get(usage, "output_tokens_details", {}) or {}, "reasoning_tokens", ""),
                                   cached_input_tokens=get(get(usage, "input_tokens_details", {}) or {}, "cached_tokens", ""))
                        parsed = parse_response(response)
                        warning = ""
                        silent = parsed["instructions"].strip().upper() == "DONT SPEAK"
                        if parsed["type"] == "Text" and not silent:
                            warning = "Text without DONT SPEAK"
                        elif parsed["type"] == "Audio" and silent:
                            warning = "Audio with DONT SPEAK"
                        row.update(status="ok", predicted_type=parsed["type"], is_audio=int(parsed["type"] == "Audio"),
                                   matches_original=int(parsed["type"] == prompt["original_type"]) if prompt["original_type"] else "",
                                   output_input=parsed["input"], output_instructions=parsed["instructions"], output_reasoning=parsed["reasoning"],
                                   decision_warning=warning, error="", debug_file="")
                        print(f"OK selected={order}/{len(selected)} source={prompt['source_file']} file_row={prompt['source_row_index']} incident={prompt['incidentId']} original={prompt['original_type'] or 'Unknown'} run={number}/{settings['n']}: {parsed['type']}", flush=True)
                    except (Exception, KeyboardInterrupt) as exc:
                        interrupted = isinstance(exc, KeyboardInterrupt)
                        row.update(status="interrupted" if interrupted else "error", predicted_type="", error=sanitized_error(exc),
                                   debug_file=str(response_path.relative_to(output_dir)) if response is not None else "")
                        if response is None and not interrupted:
                            write_json(response_path, {"error": row["error"], "response_received": False, "request_id": get(exc, "request_id", "")})
                            row["debug_file"] = str(response_path.relative_to(output_dir))
                        print(f"ERROR selected={order}/{len(selected)} run={number}/{settings['n']}: {row['error']}", file=sys.stderr, flush=True)
                        stopped = interrupted or settings["stop_on_error"]
                        # Configuration/auth errors never trigger another hundred failed calls.
                        if get(exc, "status_code") in (400, 401, 403, 404):
                            stopped = True
                    row["elapsed_seconds"] = round(time.monotonic() - start, 6)
                    append_jsonl(output_dir / "attempts.jsonl", row)
                    writer.writerow(row)
                    handle.flush()
                    os.fsync(handle.fileno())
                    rows.append(row)
                    if stopped:
                        break
                    if settings["sleep"]:
                        time.sleep(settings["sleep"])
                if stopped:
                    break
    except KeyboardInterrupt:
        interrupted = True
    finally:
        summaries, overall = summarize(rows, selected, planned_n=settings["n"])
        overall.update(model=settings["model"], reasoning_effort=settings["reasoning_effort"], seed=settings["seed"],
                       system_prompt_sha256=digest(system_prompt), project_version=__version__)
        write_reports(output_dir, summaries, overall)
        metadata.update(last_finished_at_utc=now(), total_recorded_attempts=len(rows), state="interrupted" if interrupted else ("stopped_on_error" if stopped else "finished"))
        write_json(output_dir / "run_metadata.json", metadata)
        print_summary(overall)
        print(f"Results: {output_dir}")
    return 130 if interrupted else (1 if any(row["status"] != "ok" for row in rows) else 0)


def make_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="Test independent Audio/Text decisions over n repetitions of m sampled prompts.")
    parser.add_argument("--config", type=Path, default=ROOT / "config.json")
    parser.add_argument("--input", nargs="+")
    parser.add_argument("--file-pattern")
    parser.add_argument("--no-recursive", action="store_true", default=None)
    parser.add_argument("--output-dir", type=Path)
    parser.add_argument("--model")
    parser.add_argument("--n", type=int)
    parser.add_argument("--m", type=int)
    parser.add_argument("--selection", choices=["random", "first"])
    parser.add_argument("--sampling-mode", choices=["file", "row"])
    parser.add_argument("--balance-original-type", action="store_true", default=None)
    parser.add_argument("--only-original-type", choices=["Audio", "Text"])
    parser.add_argument("--seed", type=int)
    parser.add_argument("--temperature", type=float)
    parser.add_argument("--reasoning-effort", choices=["default", "none", "minimal", "low", "medium", "high"])
    parser.add_argument("--max-output-tokens", type=int)
    parser.add_argument("--sleep", type=float)
    parser.add_argument("--timeout", type=float)
    parser.add_argument("--sdk-max-retries", type=int)
    parser.add_argument("--system-prompt-file")
    parser.add_argument("--output-format", choices=["json-schema", "json-object", "text"])
    stop = parser.add_mutually_exclusive_group()
    stop.add_argument("--stop-on-error", dest="stop_on_error", action="store_true", default=None)
    stop.add_argument("--continue-on-error", dest="stop_on_error", action="store_false")
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--resume", action="store_true", help="Use frozen run settings/selection and skip all already recorded attempts, including failures")
    parser.add_argument("--selected-prompts", type=Path, help="Replay a v4 selected_prompts.csv instead of resampling")
    return parser


def main(argv: list[str] | None = None) -> int:
    args = make_parser().parse_args(argv)
    settings = dict(DEFAULTS)
    if args.config.is_file():
        custom = json.loads(args.config.read_text(encoding="utf-8-sig"))
        if not isinstance(custom, dict) or set(custom) - set(DEFAULTS):
            raise ValueError("config.json must be an object with recognized keys only")
        settings.update(custom)
    elif args.config != ROOT / "config.json":
        raise FileNotFoundError(f"Config file missing: {args.config}")
    for name in DEFAULTS:
        value = getattr(args, name, None)
        if value is not None:
            settings[name] = value
    output_dir = args.output_dir or default_output()
    if args.resume:
        if not args.output_dir:
            raise ValueError("--resume requires --output-dir for an existing v4 run")
        if args.selected_prompts:
            raise ValueError("Resume uses the stored selection, not --selected-prompts")
        metadata = json.loads((output_dir / "run_metadata.json").read_text(encoding="utf-8"))
        stored_settings = metadata["settings"]
        for name in DEFAULTS:
            explicit = getattr(args, name, None)
            if explicit is not None and explicit != stored_settings[name]:
                raise ValueError(f"Cannot change {name} while resuming. Use a new output directory for a new experiment.")
        settings = stored_settings
        selected = load_selection(output_dir / "selected_prompts.csv")
        system_prompt = (output_dir / "system_prompt.txt").read_bytes().decode("utf-8")
        if digest(system_prompt) != metadata["system_prompt_sha256"] or digest(json.dumps(selected, sort_keys=True, ensure_ascii=False)) != metadata["selection_sha256"]:
            # Selection normalizes CSV numeric fields, so its hash uses the normalized load_selection representation.
            raise ValueError("Frozen system prompt or selected prompts have changed; refusing to mix conditions.")
        previous = read_jsonl(output_dir / "attempts.jsonl")
        print(f"Resuming frozen configuration; {len(previous)} recorded attempts will not be called again.")
    else:
        validate_settings(settings)
        prompt_path = Path(settings["system_prompt_file"])
        if not prompt_path.is_absolute() and not prompt_path.exists():
            prompt_path = ROOT / prompt_path
        system_prompt = prompt_path.read_bytes().decode("utf-8-sig")
        if not system_prompt.strip():
            raise ValueError("System prompt file is empty")
        if args.selected_prompts:
            selected = load_selection(args.selected_prompts)
            print(f"Replaying {len(selected)} frozen prompts; input/m/sampling options are not used.")
            loaded_distribution: dict[str, int] = {}
            input_files: list[Path] = []
        else:
            input_files = resolve_input_files(settings["input"], settings["file_pattern"], not settings["no_recursive"])
            loaded = load_prompts(input_files)
            loaded_distribution = dict(Counter(row["original_type"] or "Unknown" for row in loaded))
            selected = select_prompts(loaded, settings["m"], settings["seed"], settings["sampling_mode"], settings["selection"], settings["balance_original_type"], settings["only_original_type"])
            print(f"Loaded {len(loaded)} CSV rows from {len(input_files)} file(s). Original type distribution: {loaded_distribution}")
        if output_dir.exists() and any(output_dir.iterdir()):
            raise FileExistsError(f"Output folder is not empty: {output_dir}. Use a new folder or --resume; existing runs are never overwritten.")
        output_dir.mkdir(parents=True, exist_ok=True)
        write_csv(output_dir / "selected_prompts.csv", selected, SELECTED_FIELDS)
        selected = load_selection(output_dir / "selected_prompts.csv")
        (output_dir / "system_prompt.txt").write_bytes(system_prompt.encode("utf-8"))
        try:
            sdk_version = importlib.metadata.version("openai")
        except importlib.metadata.PackageNotFoundError:
            sdk_version = "not installed"
        metadata = {"project_version": __version__, "created_at_utc": now(), "python_version": sys.version,
                    "openai_sdk_version": sdk_version, "api_endpoint": "https://api.openai.com/v1/responses",
                    "settings": settings, "system_prompt_sha256": digest(system_prompt),
                    "selection_sha256": digest(json.dumps(selected, sort_keys=True, ensure_ascii=False)),
                    "input_files": [str(path) for path in input_files], "loaded_original_distribution": loaded_distribution,
                    "planned_calls": len(selected) * settings["n"], "state": "prepared"}
        write_json(output_dir / "run_metadata.json", metadata)
        write_json(output_dir / "request_template.json", request_kwargs(settings, system_prompt, "<USER_PROMPT_FROM_SELECTED_PROMPTS_CSV>"))
        previous = []
    validate_settings(settings)
    print(f"Selected {len(selected)} prompts; planned logical calls: {len(selected) * settings['n']}")
    print("Selected original type distribution: " + str(dict(Counter(row['original_type'] or 'Unknown' for row in selected))))
    print(f"Model={settings['model']}; effort={settings['reasoning_effort']}; format={settings['output_format']}; system SHA256={digest(system_prompt)}")
    print(f"Selected prompts and settings saved to: {output_dir}")
    if args.dry_run:
        for row in selected:
            print(f"  {row['source_file']} row={row['source_row_index']} incident={row['incidentId']} original={row['original_type'] or 'Unknown'} chars={row['prompt_chars']}")
        print("Dry run complete. No API calls. Add --resume with this output directory to execute this exact selection.")
        return 0
    lock_path = output_dir / ".run.lock"
    try:
        with lock_path.open("x", encoding="utf-8") as lock:
            json.dump({"pid": os.getpid(), "started_at_utc": now()}, lock)
    except FileExistsError as exc:
        raise RuntimeError(f"Run is locked: {lock_path}. Do not launch concurrent resumes. After a crash, first verify the previous process has stopped, then remove the stale .run.lock.") from exc
    client = None
    try:
        client = make_client(settings)
        return execute(selected, settings, system_prompt, output_dir, metadata, client, previous)
    finally:
        if client is not None:
            client.close()
        lock_path.unlink(missing_ok=True)
