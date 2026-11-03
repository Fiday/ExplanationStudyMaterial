#!/usr/bin/env python3
"""Project entry point. No third-party packages are needed for offline tasks."""
from __future__ import annotations
import argparse
import importlib.metadata
import json
import os
import platform
import subprocess
import sys
from datetime import datetime
from pathlib import Path
from reliability.common import ROOT
from reliability import __version__


def doctor() -> int:
    from reliability.runner import load_local_env
    print(f"GPT Reliability Testing {__version__}")
    print(f"Python: {sys.version.split()[0]}; OS: {platform.system()}; executable: {sys.executable}")
    print(f"Project root: {ROOT}")
    try:
        print("OpenAI SDK: " + importlib.metadata.version("openai"))
    except importlib.metadata.PackageNotFoundError:
        print("OpenAI SDK: not installed (offline commands still work)")
    load_local_env()
    print("Local API key: " + ("configured (value hidden)" if os.environ.get("OPENAI_API_KEY") else "not configured"))
    print("No network/API calls were made.")
    return 0


def demo(argv: list[str]) -> int:
    from reliability.analysis import analyze_file
    from reliability.exporter import convert
    parser = argparse.ArgumentParser(description="Offline demo using the raw results supplied with this project.")
    parser.add_argument("--output", type=Path, default=ROOT / "demo_output" / datetime.now().strftime("%Y%m%d_%H%M%S_%f"))
    args = parser.parse_args(argv)
    if args.output.exists() and any(args.output.iterdir()):
        raise FileExistsError("Demo output directory must be empty.")
    source = ROOT / "examples" / "raw_runs_uploaded.csv"
    analyze_file(source, args.output / "analysis", planned_n=20)
    convert(source, args.output / "output", index_mode="sequential-within-folder", only_ok=True)
    print(f"Offline demo finished: {args.output}")
    return 0


def menu() -> int:
    os.chdir(ROOT)
    while True:
        print("\nGPT Reliability Testing\n  1  Check installation (offline)\n  2  Offline demo: analyze + export supplied results\n  3  Preview configured prompt selection (no API calls)\n  4  Run configured experiment (paid API calls)\n  5  Open config.json\n  6  Run offline tests\n  7  Show command help\n  0  Exit")
        answer = input("Choose: ").strip()
        if answer == "0":
            return 0
        if answer == "5":
            if os.name == "nt":
                subprocess.run(["notepad.exe", str(ROOT / "config.json")], check=False)
            else:
                print((ROOT / "config.json").read_text(encoding="utf-8"))
            continue
        command = {"1": ["doctor"], "2": ["demo"], "3": ["run", "--dry-run"], "4": ["run"], "6": ["test"], "7": ["help"]}.get(answer)
        if not command:
            continue
        if answer == "4":
            config = json.loads((ROOT / "config.json").read_text(encoding="utf-8"))
            print(f"Config: model={config['model']}; n={config['n']}; m={config['m']} (0 means ALL rows).")
            print("This sends selected prompts, including their histories, to the OpenAI API and may incur charges.")
            if input("Type RUN to proceed: ").strip() != "RUN":
                continue
        subprocess.run([sys.executable, str(ROOT / "project.py"), *command], cwd=ROOT, check=False)


def main(argv: list[str] | None = None) -> int:
    args = list(sys.argv[1:] if argv is None else argv)
    command = args.pop(0) if args else "help"
    if command in ("help", "--help", "-h"):
        print("Usage: python project.py COMMAND [OPTIONS]\n\nCommands:\n  run      Sample CSV prompts and repeat API calls; use --dry-run first\n  analyze  Recalculate per-prompt and original-agreement results offline\n  export   Export text fields to incident_session folders offline\n  demo     Analyze and export the supplied raw results without API calls\n  doctor   Check local setup without contacting the API\n  test     Run offline unit tests\n  menu     Interactive launcher\n\nUse python project.py COMMAND --help for options.")
        return 0
    if command == "doctor":
        return doctor()
    if command == "demo":
        return demo(args)
    if command == "menu":
        return menu()
    if command == "test":
        return subprocess.call([sys.executable, "-m", "unittest", "discover", "-s", str(ROOT / "tests"), "-v"], cwd=ROOT)
    if command == "run":
        from reliability.runner import main as run_main
        return run_main(args)
    if command == "analyze":
        from reliability.analysis import main as analyze_main
        return analyze_main(args)
    if command == "export":
        from reliability.exporter import main as export_main
        return export_main(args)
    raise ValueError(f"Unknown command {command!r}; use project.py --help")


def safe_main(argv: list[str] | None = None) -> int:
    try:
        return main(argv)
    except KeyboardInterrupt:
        print("Interrupted.", file=sys.stderr)
        return 130
    except Exception as exc:
        from reliability.runner import sanitized_error
        print("ERROR: " + sanitized_error(exc), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(safe_main())
