"""Offline regression tests; no API key, network, or paid calls."""
from __future__ import annotations
import contextlib
import csv
import io
import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from reliability.analysis import entropy_binary, pairwise_agreement, summarize
from reliability.common import digest, normalize_type, read_csv, read_jsonl, write_csv
from reliability.exporter import COLUMNS, build_plan, convert, extract_session_id
from reliability.runner import DEFAULTS, execute, main as run_main, make_parser, parse_response, request_kwargs, validate_settings
from reliability.sampling import load_prompts, resolve_input_files, select_prompts


def fake_response(decision="Audio", status="completed"):
    return {"id": "resp_mock", "status": status, "model": "gpt-5-mini-2025-08-07", "output_text": json.dumps({"input": "A line.\nSecond line: äöü.", "instructions": "DONT SPEAK" if decision == "Text" else "Speak calmly.", "type": decision, "reasoning": "Preference summary."}), "usage": {"input_tokens": 10, "output_tokens": 20, "output_tokens_details": {"reasoning_tokens": 5}}}


def result_row(original="Audio", decision="Audio", run=1, prompt="1", status="ok"):
    return {"source_file": "expl\\P_8_s2_explanations.csv", "source_row_index": prompt, "incidentId": prompt, "run_index": run,
            "original_type": original, "predicted_type": decision, "status": status, "prompt_id": f"row{prompt}"}


class StatisticsTests(unittest.TestCase):
    def test_normalize_boolean_labels(self):
        self.assertEqual(normalize_type("True"), "Audio")
        self.assertEqual(normalize_type("False"), "Text")
        self.assertEqual(normalize_type(None), "")

    def test_entropy_bits(self):
        self.assertEqual(entropy_binary(10, 10), 1.0)
        self.assertEqual(entropy_binary(20, 0), 0.0)
        self.assertIsNone(entropy_binary(0, 0))

    def test_pairwise_without_replacement(self):
        self.assertEqual(pairwise_agreement(20, 0), 1)
        self.assertAlmostEqual(pairwise_agreement(10, 10), 180 / 380)
        self.assertIsNone(pairwise_agreement(1, 0))
        self.assertIsNone(pairwise_agreement(0, 0))

    def test_repeatability_does_not_imply_original_agreement(self):
        rows = [result_row("Text", "Audio", run=i) for i in range(1, 5)]
        per, overall = summarize(rows)
        self.assertEqual(per[0]["majority_rate"], 1.0)
        self.assertEqual(per[0]["agreement_with_original_rate"], 0.0)
        self.assertEqual(overall["original_text_to_repeated_text_rate"], 0.0)

    def test_ties_not_assigned_to_audio(self):
        per, overall = summarize([result_row(run=1), result_row(decision="Text", run=2)])
        self.assertEqual(per[0]["majority_type"], "Tie")
        self.assertIsNone(per[0]["majority_matches_original"])
        self.assertEqual(overall["majority_type_confusion_matrix"]["Audio"]["Tie"], 1)
        self.assertIsNone(overall["majority_agreement_excluding_ties_rate"])

    def test_failures_and_unattempted(self):
        rows = [result_row(run=1), result_row(decision="", run=2, status="error")]
        per, overall = summarize(rows, planned_n=4)
        self.assertEqual(per[0]["ok_n"], 1)
        self.assertEqual(per[0]["error_n"], 1)
        self.assertEqual(per[0]["not_attempted_n"], 2)
        self.assertEqual(overall["overall_agreement_with_original_rate"], 1.0)

    def test_no_valid_runs_and_missing_original(self):
        per, overall = summarize([result_row(decision="", status="error")])
        self.assertEqual(per[0]["majority_type"], "NoValidRuns")
        self.assertIsNone(overall["overall_audio_rate"])
        _, overall = summarize([result_row(original="")])
        self.assertIsNone(overall["overall_agreement_with_original_rate"])
        self.assertEqual(overall["valid_runs_unknown_original"], 1)

    def test_duplicate_attempts_rejected(self):
        with self.assertRaises(ValueError):
            summarize([result_row(), result_row()])

    def test_original_consistency_checked(self):
        with self.assertRaises(ValueError):
            summarize([result_row(run=1), result_row(original="Text", run=2)])

    def test_micro_and_macro_separate(self):
        rows = [result_row(run=1)] + [result_row("Text", "Audio", run=i, prompt="2") for i in range(1, 4)]
        _, overall = summarize(rows)
        self.assertEqual(overall["overall_agreement_with_original_rate"], 0.25)
        self.assertEqual(overall["macro_mean_agreement_with_original_rate"], 0.5)


class SamplingTests(unittest.TestCase):
    def rows(self):
        return [dict(source_file=f"file{i % 3}", original_type="Audio" if i % 2 == 0 else "Text", prompt_id=str(i)) for i in range(12)]

    def test_seed_and_no_replacement(self):
        first = select_prompts(self.rows(), 8, seed=12)
        second = select_prompts(self.rows(), 8, seed=12)
        self.assertEqual(first, second)
        self.assertEqual(len({row["prompt_id"] for row in first}), 8)

    def test_balance_and_filter(self):
        rows = select_prompts(self.rows(), 8, balance_original_type=True)
        self.assertEqual(sum(row["original_type"] == "Audio" for row in rows), 4)
        self.assertTrue(all(row["original_type"] == "Text" for row in select_prompts(self.rows(), 3, only_original_type="Text")))

    def test_multiline_and_case_insensitive_prompt_header(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "P_1_s2_explanations.csv"
            text = 'History:\n"quoted", and äöü\n'
            write_csv(path, [{"UserPrompt": text, "incidentId": "4", "type": "False"}], ["UserPrompt", "incidentId", "type"])
            rows = load_prompts([path])
            self.assertEqual(rows[0]["userPrompt"], text)
            self.assertEqual(rows[0]["original_type"], "Text")
            self.assertEqual(resolve_input_files([temp], "*explanations.csv"), [path])

    def test_empty_prompt_rejected(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "explanations.csv"
            write_csv(path, [{"userPrompt": " ", "incidentId": "1"}], ["userPrompt", "incidentId"])
            with self.assertRaises(ValueError):
                load_prompts([path])


class ExportTests(unittest.TestCase):
    def rows(self):
        return [dict(source_file=f"expl\\P_{participant}_s2_explanations.csv", incidentId="4", run_index="1", status="ok", **{column: f'{column} line 1\nline 2 äöü' for column in COLUMNS}) for participant in (1, 8)]

    def test_session_only(self):
        self.assertEqual(extract_session_id("expl\\P_8_s2_explanations.csv"), "s2")
        self.assertEqual(extract_session_id("/data/P_12_S3_explanations.csv"), "s3")

    def test_unknown_session_rejected(self):
        with self.assertRaises(ValueError):
            extract_session_id("explanations.csv")

    def test_original_index_collisions_rejected(self):
        with self.assertRaisesRegex(ValueError, "Path collision"):
            build_plan(self.rows(), Path("output"))

    def test_sequential_preserves_all_rows_and_content(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = root / "raw.csv"
            write_csv(source, self.rows(), list(self.rows()[0]))
            with contextlib.redirect_stdout(io.StringIO()):
                plan = convert(source, root / "output", index_mode="sequential-within-folder")
            self.assertEqual(len(plan), 6)
            for item in plan:
                self.assertEqual((root / "output" / item["output_path"]).read_text(encoding="utf-8"), item["text"])
            self.assertTrue((root / "output/4_s2/output_input/2.txt").exists())
            self.assertTrue((root / "output/manifest.csv").exists())

    def test_preflight_existing_path_writes_nothing(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = root / "raw.csv"
            write_csv(source, self.rows()[:1], list(self.rows()[0]))
            blocked = root / "output/4_s2/output_reasoning/1.txt"
            blocked.parent.mkdir(parents=True)
            blocked.write_text("keep", encoding="utf-8")
            with self.assertRaises(FileExistsError):
                convert(source, root / "output")
            self.assertFalse((root / "output/4_s2/output_input/1.txt").exists())
            self.assertEqual(blocked.read_text(), "keep")

    def test_dry_run_no_files(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = root / "raw.csv"
            write_csv(source, self.rows()[:1], list(self.rows()[0]))
            with contextlib.redirect_stdout(io.StringIO()):
                convert(source, root / "output", dry_run=True)
            self.assertFalse((root / "output").exists())


class ApiAndResumeTests(unittest.TestCase):
    def test_custom_gpt5_temperature_fails_before_api(self):
        with self.assertRaisesRegex(ValueError, "temperature"):
            validate_settings(dict(DEFAULTS, temperature=0.7))

    def test_request_uses_history_unchanged_and_no_conversation(self):
        request = request_kwargs(DEFAULTS, "SYSTEM", "history\nprevious sessions\n")
        self.assertEqual(request["input"][1]["content"], "history\nprevious sessions\n")
        self.assertNotIn("previous_response_id", request)
        self.assertNotIn("temperature", request)
        self.assertFalse(request["store"])
        self.assertTrue(request["text"]["format"]["strict"])

    def test_parse_raw_text_and_nested_response(self):
        response = fake_response("Text")
        self.assertEqual(parse_response(response)["type"], "Text")
        text = response.pop("output_text")
        response["output"] = [{"type": "reasoning"}, {"content": [{"type": "output_text", "text": text}]}]
        self.assertEqual(parse_response(response)["type"], "Text")

    def test_incomplete_and_invalid_response_rejected(self):
        with self.assertRaisesRegex(ValueError, "incomplete"):
            parse_response(fake_response(status="incomplete"))
        with self.assertRaises(ValueError):
            parse_response(dict(fake_response(), output_text='{"type":"Audio"}'))

    def test_no_refusal_fallback_to_audio(self):
        response = {"status": "completed", "output": [{"content": [{"type": "refusal", "refusal": "Cannot respond"}]}]}
        with self.assertRaisesRegex(ValueError, "refusal"):
            parse_response(response)

    def test_cli_stop_default_allows_config(self):
        args = make_parser().parse_args([])
        self.assertIsNone(args.stop_on_error)

    def test_dry_run_then_resume_and_skip_completed(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = root / "P_1_s2_explanations.csv"
            out = root / "results"
            write_csv(source, [{"userPrompt": "history", "incidentId": "1", "type": "Text"}], ["userPrompt", "incidentId", "type"])
            args = ["--input", str(source), "--m", "1", "--n", "2", "--output-dir", str(out), "--dry-run"]
            calls = []
            client = SimpleNamespace(responses=SimpleNamespace(create=lambda **kwargs: calls.append(kwargs) or fake_response("Text")), close=lambda: None)
            with contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(run_main(args), 0)
                with patch("reliability.runner.make_client", return_value=client):
                    self.assertEqual(run_main(["--output-dir", str(out), "--resume"]), 0)
                    self.assertEqual(run_main(["--output-dir", str(out), "--resume"]), 0)
            self.assertEqual(len(calls), 2)
            self.assertEqual(len(read_jsonl(out / "attempts.jsonl")), 2)
            rows, _ = read_csv(out / "raw_runs.csv")
            self.assertEqual(len(rows), 2)
            self.assertEqual(rows[0]["output_reasoning"], "Preference summary.")
            metadata = json.loads((out / "run_metadata.json").read_text())
            self.assertEqual(metadata["total_recorded_attempts"], 2)

    def test_changed_condition_cannot_resume(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = root / "P_1_s2_explanations.csv"
            out = root / "results"
            write_csv(source, [{"userPrompt": "history", "incidentId": "1"}], ["userPrompt", "incidentId"])
            with contextlib.redirect_stdout(io.StringIO()):
                run_main(["--input", str(source), "--m", "1", "--output-dir", str(out), "--dry-run"])
            with self.assertRaisesRegex(ValueError, "Cannot change"):
                run_main(["--resume", "--output-dir", str(out), "--n", "999"])

    def test_failure_is_journaled_not_silently_resampled(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            selected = [dict(prompt_id="row1", source_file="P_1_s2.csv", source_row_index=1, incidentId="1", original_type="Text", userPrompt="H", prompt_sha256=digest("H"), selection_order=1)]
            client = SimpleNamespace(responses=SimpleNamespace(create=lambda **kwargs: fake_response(status="incomplete")))
            with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                code = execute(selected, dict(DEFAULTS, n=2), "S", root, {}, client)
            self.assertEqual(code, 1)
            rows = read_jsonl(root / "attempts.jsonl")
            self.assertEqual(len(rows), 1)
            self.assertEqual(rows[0]["status"], "error")
            report = json.loads((root / "overall_summary.json").read_text())
            self.assertEqual(report["total_not_attempted_calls"], 1)
            self.assertIsNone(report["overall_audio_rate"])


if __name__ == "__main__":
    unittest.main()
