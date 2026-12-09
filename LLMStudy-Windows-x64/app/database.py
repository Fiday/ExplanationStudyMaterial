from __future__ import annotations

import csv
import hashlib
import json
import random
import re
import secrets
import sqlite3
import uuid
from collections import defaultdict
from contextlib import contextmanager
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Iterable, Iterator

from .config import settings
from .security import generate_resume_code


APP_VERSION = "1.4.0"
VALID_TRANSITIONS = ("1-2", "2-3")
ATTENTION_TRANSITION = "attention"
ATTENTION_PAIR_POOL_SIZE = 64
MAX_ATTENTION_CHECKS = 20

CRITICALITY_LABELS = {"0": "Low", "1": "High"}
DENSITY_LABELS = {"0": "Low", "1": "High"}
ROAD_LABELS = {"0": "Urban", "1": "Highway"}


@dataclass(frozen=True)
class ExplanationRecord:
    participant_id: str
    session: int
    criticality: str
    density: str
    road_type: str
    incident_id: str
    incident_type: str
    incident_description: str
    technical_details: str
    constraints: str
    previous_session_history: str
    matching_history_json: str
    explanation: str
    instruction: str
    type_audio: bool
    response_audio_path: str
    reasoning: str
    user_prompt: str


@dataclass(frozen=True)
class PairImport:
    pair_id: str
    source_participant_id: str
    from_session: int
    to_session: int
    transition: str
    criticality: str
    density: str
    road_type: str
    earlier: ExplanationRecord
    later: ExplanationRecord
    review_match_status: str
    original_level_of_detail: str
    original_level_of_empathy: str
    original_frequency_of_use: str


def utc_now() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="seconds")


def normalize_code(value: Any) -> str:
    text = str(value or "").strip()
    try:
        number = float(text)
        if number.is_integer():
            return str(int(number))
    except ValueError:
        pass
    return text


def parse_bool(value: Any) -> bool:
    return str(value or "").strip().lower() in {"true", "1", "yes", "audio"}


def extract_incident_description(prompt: str) -> str:
    match = re.search(r"(?im)^\s*-\s*Description:\s*(.*?)\s*$", prompt or "")
    if not match:
        return ""
    return re.sub(r"\s+", " ", match.group(1)).strip()




def extract_prompt_field(prompt: str, label: str) -> str:
    match = re.search(
        rf"(?im)^\s*-\s*{re.escape(label)}:\s*(.*?)\s*$",
        prompt or "",
    )
    if not match:
        return ""
    return re.sub(r"\s+", " ", match.group(1)).strip()


def extract_prompt_section(
    prompt: str,
    start_heading: str,
    end_headings: tuple[str, ...],
) -> str:
    start = re.search(
        rf"(?im)^\s*{re.escape(start_heading)}\s*$",
        prompt or "",
    )
    if not start:
        return ""
    remainder = (prompt or "")[start.end():]
    end_positions: list[int] = []
    for heading in end_headings:
        match = re.search(
            rf"(?im)^\s*{re.escape(heading)}\s*$",
            remainder,
        )
        if match:
            end_positions.append(match.start())
    if end_positions:
        remainder = remainder[: min(end_positions)]
    return remainder.strip()



def parse_matching_previous_feedback(
    prompt: str,
    current_criticality: str,
    current_density: str,
    current_road_type: str,
) -> list[dict[str, Any]]:
    """Parse prior-session incidents and keep only exact scenario matches.

    The source prompt contains a human-readable but nested text section. This
    parser turns it into structured records so the browser can present one
    clear box per prior session instead of exposing the raw prompt text.
    """
    section = extract_prompt_section(
        prompt,
        "Previous Sessions Feedback:",
        ("Return format:",),
    )
    if not section:
        return []

    target = (
        CRITICALITY_LABELS.get(current_criticality, current_criticality).lower(),
        DENSITY_LABELS.get(current_density, current_density).lower(),
        ROAD_LABELS.get(current_road_type, current_road_type).lower(),
    )

    sessions: dict[int, list[dict[str, Any]]] = defaultdict(list)
    current_session: int | None = None
    current_incident: dict[str, Any] | None = None

    def flush_incident() -> None:
        nonlocal current_incident
        if current_session is None or current_incident is None:
            current_incident = None
            return

        scenario = current_incident.get("scenario", {})
        candidate = (
            str(scenario.get("criticality", "")).strip().lower(),
            str(scenario.get("density", "")).strip().lower(),
            str(scenario.get("road_type", "")).strip().lower(),
        )
        if candidate == target:
            sessions[current_session].append(current_incident)
        current_incident = None

    for raw_line in section.splitlines():
        line = raw_line.strip()
        if not line:
            continue

        match = re.match(r"Session\s+(\d+)\b", line, re.IGNORECASE)
        if match:
            flush_incident()
            current_session = int(match.group(1))
            continue

        match = re.match(r"Incident\s+(\d+)\b", line, re.IGNORECASE)
        if match:
            flush_incident()
            current_incident = {
                "incident_number": int(match.group(1)),
                "description": "",
                "scenario": {
                    "criticality": "",
                    "density": "",
                    "road_type": "",
                },
                "feedback": {
                    "detail": "",
                    "empathy": "",
                    "frequency": "",
                },
            }
            continue

        if current_incident is None:
            continue

        field_patterns = (
            (r"Description:\s*(.*)", ("description",)),
            (r"-\s*Event Criticality:\s*(.*)", ("scenario", "criticality")),
            (r"-\s*Traffic Density:\s*(.*)", ("scenario", "density")),
            (r"-\s*Road Type:\s*(.*)", ("scenario", "road_type")),
            (r"-\s*Level of Detail Feedback:\s*(.*)", ("feedback", "detail")),
            (r"-\s*Level of Empathy Feedback:\s*(.*)", ("feedback", "empathy")),
            (r"-\s*Frequency of Use Feedback:\s*(.*)", ("feedback", "frequency")),
        )
        for pattern, path in field_patterns:
            match = re.match(pattern, line, re.IGNORECASE)
            if not match:
                continue
            value = re.sub(r"\s+", " ", match.group(1)).strip()
            if len(path) == 1:
                current_incident[path[0]] = value
            else:
                current_incident[path[0]][path[1]] = value
            break

    flush_incident()

    return [
        {"session": session, "incidents": incidents}
        for session, incidents in sorted(sessions.items())
        if incidents
    ]


def file_hash(paths: Iterable[Path | None]) -> str:
    digest = hashlib.sha256()
    for path in paths:
        if path is None:
            continue
        digest.update(path.name.encode("utf-8"))
        with path.open("rb") as handle:
            for chunk in iter(lambda: handle.read(1024 * 1024), b""):
                digest.update(chunk)
    return digest.hexdigest()


def stable_pair_id(
    participant_id: str,
    from_session: int,
    to_session: int,
    criticality: str,
    density: str,
    road_type: str,
    earlier_incident_id: str,
    later_incident_id: str,
) -> str:
    payload = "|".join(
        [
            participant_id,
            str(from_session),
            str(to_session),
            criticality,
            density,
            road_type,
            earlier_incident_id,
            later_incident_id,
        ]
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()[:24]


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as handle:
        return list(csv.DictReader(handle))


def load_explanations(path: Path) -> list[ExplanationRecord]:
    rows = read_csv(path)
    if not rows:
        raise RuntimeError(f"No rows found in {path}")

    required = {
        "input",
        "participantId",
        "sessionIndex",
        "scenarioSetting_eventCriticality",
        "scenarioSetting_trafficDensity",
        "scenarioSetting_roadType",
        "incidentId",
        "userPrompt",
        "instruction",
        "type",
        "responseAudioPath",
    }
    missing = required - set(rows[0])
    if missing:
        raise RuntimeError(
            "CombinedExplanations.csv is missing columns: "
            + ", ".join(sorted(missing))
        )

    output: list[ExplanationRecord] = []
    for row in rows:
        prompt = row.get("userPrompt", "") or ""
        criticality = normalize_code(row["scenarioSetting_eventCriticality"])
        density = normalize_code(row["scenarioSetting_trafficDensity"])
        road_type = normalize_code(row["scenarioSetting_roadType"])
        matching_history = parse_matching_previous_feedback(
            prompt,
            current_criticality=criticality,
            current_density=density,
            current_road_type=road_type,
        )
        output.append(
            ExplanationRecord(
                participant_id=row["participantId"].strip(),
                session=int(float(row["sessionIndex"])),
                criticality=criticality,
                density=density,
                road_type=road_type,
                incident_id=normalize_code(row["incidentId"]),
                incident_type=extract_prompt_field(prompt, "Type"),
                incident_description=extract_incident_description(prompt),
                technical_details=extract_prompt_field(prompt, "Technical details"),
                constraints=extract_prompt_section(
                    prompt,
                    "Constraints:",
                    (
                        "If there is no history, stick as close as possible to the Incident description. If there is history, use it to tailor the explanation to the user, but do not contradict the incident description.",
                        "Previous Sessions Feedback:",
                        "Return format:",
                    ),
                ),
                previous_session_history=extract_prompt_section(
                    prompt,
                    "Previous Sessions Feedback:",
                    ("Return format:",),
                ),
                matching_history_json=json.dumps(
                    matching_history, ensure_ascii=False
                ),
                explanation=(row["input"] or "").strip(),
                instruction=(row["instruction"] or "").strip(),
                type_audio=parse_bool(row["type"]),
                response_audio_path=(row["responseAudioPath"] or "").strip(),
                reasoning=(row.get("Reasoning") or "").strip(),
                user_prompt=prompt.strip(),
            )
        )
    return output


def load_feedback(path: Path | None) -> dict[tuple[str, int, int, str, str, str], dict[str, str]]:
    if path is None or not path.exists():
        return {}
    rows = read_csv(path)
    if not rows:
        return {}

    required = {
        "participantId",
        "fromSession",
        "toSession",
        "eventCriticality",
        "trafficDensity",
        "roadType",
        "reviewMatchStatus",
        "levelOfDetail",
        "levelOfEmpathy",
        "frequencyOfUse",
    }
    missing = required - set(rows[0])
    if missing:
        raise RuntimeError(
            "feedback_transition_rows.csv is missing columns: "
            + ", ".join(sorted(missing))
        )

    lookup: dict[tuple[str, int, int, str, str, str], dict[str, str]] = {}
    for row in rows:
        key = (
            row["participantId"].strip(),
            int(float(row["fromSession"])),
            int(float(row["toSession"])),
            normalize_code(row["eventCriticality"]),
            normalize_code(row["trafficDensity"]),
            normalize_code(row["roadType"]),
        )
        lookup.setdefault(key, row)
    return lookup


def build_pairs(
    explanations: list[ExplanationRecord],
    feedback: dict[tuple[str, int, int, str, str, str], dict[str, str]],
) -> tuple[list[PairImport], list[str]]:
    index: dict[tuple[str, int, str, str, str], list[ExplanationRecord]] = defaultdict(list)
    participant_scenarios: set[tuple[str, str, str, str]] = set()

    for record in explanations:
        index[
            (
                record.participant_id,
                record.session,
                record.criticality,
                record.density,
                record.road_type,
            )
        ].append(record)
        participant_scenarios.add(
            (
                record.participant_id,
                record.criticality,
                record.density,
                record.road_type,
            )
        )

    output: list[PairImport] = []
    issues: list[str] = []

    for participant_id, criticality, density, road_type in sorted(participant_scenarios):
        for from_session, to_session in ((1, 2), (2, 3)):
            earlier = index.get(
                (participant_id, from_session, criticality, density, road_type),
                [],
            )
            later = index.get(
                (participant_id, to_session, criticality, density, road_type),
                [],
            )
            if len(earlier) != 1 or len(later) != 1:
                issues.append(
                    f"{participant_id} {from_session}->{to_session} "
                    f"scenario {criticality}/{density}/{road_type}: "
                    f"{len(earlier)} earlier, {len(later)} later"
                )
                continue

            earlier_record = earlier[0]
            later_record = later[0]
            transition = f"{from_session}-{to_session}"
            feedback_row = feedback.get(
                (
                    participant_id,
                    from_session,
                    to_session,
                    criticality,
                    density,
                    road_type,
                ),
                {},
            )
            output.append(
                PairImport(
                    pair_id=stable_pair_id(
                        participant_id,
                        from_session,
                        to_session,
                        criticality,
                        density,
                        road_type,
                        earlier_record.incident_id,
                        later_record.incident_id,
                    ),
                    source_participant_id=participant_id,
                    from_session=from_session,
                    to_session=to_session,
                    transition=transition,
                    criticality=criticality,
                    density=density,
                    road_type=road_type,
                    earlier=earlier_record,
                    later=later_record,
                    review_match_status=feedback_row.get("reviewMatchStatus", ""),
                    original_level_of_detail=feedback_row.get("levelOfDetail", ""),
                    original_level_of_empathy=feedback_row.get("levelOfEmpathy", ""),
                    original_frequency_of_use=feedback_row.get("frequencyOfUse", ""),
                )
            )

    output.sort(key=lambda pair: pair.pair_id)
    return output, issues


SCHEMA = """
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS meta (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS study_settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL,
    updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS pairs (
    pair_id TEXT PRIMARY KEY,
    dataset_sha256 TEXT NOT NULL,
    source_participant_id TEXT NOT NULL,
    from_session INTEGER NOT NULL,
    to_session INTEGER NOT NULL,
    transition TEXT NOT NULL,
    event_criticality_code TEXT NOT NULL,
    event_criticality_label TEXT NOT NULL,
    traffic_density_code TEXT NOT NULL,
    traffic_density_label TEXT NOT NULL,
    road_type_code TEXT NOT NULL,
    road_type_label TEXT NOT NULL,
    earlier_incident_id TEXT NOT NULL,
    later_incident_id TEXT NOT NULL,
    earlier_incident_type TEXT NOT NULL DEFAULT '',
    later_incident_type TEXT NOT NULL DEFAULT '',
    earlier_incident_description TEXT NOT NULL,
    later_incident_description TEXT NOT NULL,
    earlier_technical_details TEXT NOT NULL DEFAULT '',
    later_technical_details TEXT NOT NULL DEFAULT '',
    earlier_constraints TEXT NOT NULL DEFAULT '',
    later_constraints TEXT NOT NULL DEFAULT '',
    earlier_previous_session_history TEXT NOT NULL DEFAULT '',
    later_previous_session_history TEXT NOT NULL DEFAULT '',
    earlier_matching_history_json TEXT NOT NULL DEFAULT '[]',
    later_matching_history_json TEXT NOT NULL DEFAULT '[]',
    earlier_explanation TEXT NOT NULL,
    later_explanation TEXT NOT NULL,
    earlier_instruction TEXT NOT NULL,
    later_instruction TEXT NOT NULL,
    earlier_type_audio INTEGER NOT NULL,
    later_type_audio INTEGER NOT NULL,
    earlier_response_audio_path TEXT NOT NULL,
    later_response_audio_path TEXT NOT NULL,
    earlier_reasoning TEXT NOT NULL DEFAULT '',
    later_reasoning TEXT NOT NULL DEFAULT '',
    earlier_user_prompt TEXT NOT NULL DEFAULT '',
    later_user_prompt TEXT NOT NULL DEFAULT '',
    original_review_match_status TEXT NOT NULL,
    original_level_of_detail TEXT NOT NULL,
    original_level_of_empathy TEXT NOT NULL,
    original_frequency_of_use TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_pairs_transition ON pairs(transition);
CREATE INDEX IF NOT EXISTS idx_pairs_scenario ON pairs(
    event_criticality_code, traffic_density_code, road_type_code
);

CREATE TABLE IF NOT EXISTS participants (
    participant_id TEXT PRIMARY KEY,
    resume_code TEXT UNIQUE NOT NULL,
    study_id TEXT NOT NULL,
    consent_version TEXT NOT NULL,
    created_at TEXT NOT NULL,
    consented_at TEXT NOT NULL,
    completed_at TEXT,
    comparisons_target INTEGER NOT NULL,
    attention_checks_target INTEGER NOT NULL DEFAULT 0,
    active_transitions TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS assignments (
    assignment_id TEXT PRIMARY KEY,
    participant_id TEXT NOT NULL REFERENCES participants(participant_id) ON DELETE CASCADE,
    pair_id TEXT NOT NULL REFERENCES pairs(pair_id),
    trial_number INTEGER NOT NULL,
    left_is_later INTEGER NOT NULL CHECK(left_is_later IN (0, 1)),
    assigned_at TEXT NOT NULL,
    shown_at TEXT,
    comparison_submitted_at TEXT,
    reasoning_shown_at TEXT,
    submitted_at TEXT,
    detail_raw_left_to_right INTEGER CHECK(detail_raw_left_to_right BETWEEN -3 AND 3),
    empathy_raw_left_to_right INTEGER CHECK(empathy_raw_left_to_right BETWEEN -3 AND 3),
    plausibility_later INTEGER CHECK(plausibility_later BETWEEN 1 AND 7),
    comparison_elapsed_seconds REAL,
    reasoning_elapsed_seconds REAL,
    elapsed_seconds REAL,
    is_attention_check INTEGER NOT NULL DEFAULT 0 CHECK(is_attention_check IN (0, 1)),
    attention_instruction TEXT NOT NULL DEFAULT '',
    attention_expected_detail INTEGER CHECK(attention_expected_detail BETWEEN -3 AND 3),
    attention_expected_empathy INTEGER CHECK(attention_expected_empathy BETWEEN -3 AND 3),
    attention_detail_correct INTEGER CHECK(attention_detail_correct IN (0, 1)),
    attention_empathy_correct INTEGER CHECK(attention_empathy_correct IN (0, 1)),
    attention_check_passed INTEGER CHECK(attention_check_passed IN (0, 1)),
    UNIQUE(participant_id, pair_id),
    UNIQUE(participant_id, trial_number)
);

CREATE INDEX IF NOT EXISTS idx_assignments_participant_trial
ON assignments(participant_id, trial_number);
CREATE INDEX IF NOT EXISTS idx_assignments_pair ON assignments(pair_id);
CREATE INDEX IF NOT EXISTS idx_assignments_submitted ON assignments(submitted_at);
"""


PAIR_MIGRATION_COLUMNS = {
    "earlier_incident_type": "TEXT NOT NULL DEFAULT ''",
    "later_incident_type": "TEXT NOT NULL DEFAULT ''",
    "earlier_technical_details": "TEXT NOT NULL DEFAULT ''",
    "later_technical_details": "TEXT NOT NULL DEFAULT ''",
    "earlier_constraints": "TEXT NOT NULL DEFAULT ''",
    "later_constraints": "TEXT NOT NULL DEFAULT ''",
    "earlier_previous_session_history": "TEXT NOT NULL DEFAULT ''",
    "later_previous_session_history": "TEXT NOT NULL DEFAULT ''",
    "earlier_matching_history_json": "TEXT NOT NULL DEFAULT '[]'",
    "later_matching_history_json": "TEXT NOT NULL DEFAULT '[]'",
    "earlier_reasoning": "TEXT NOT NULL DEFAULT ''",
    "later_reasoning": "TEXT NOT NULL DEFAULT ''",
    "earlier_user_prompt": "TEXT NOT NULL DEFAULT ''",
    "later_user_prompt": "TEXT NOT NULL DEFAULT ''",
}

PARTICIPANT_MIGRATION_COLUMNS = {
    "attention_checks_target": "INTEGER NOT NULL DEFAULT 0",
}

ASSIGNMENT_MIGRATION_COLUMNS = {
    "comparison_submitted_at": "TEXT",
    "reasoning_shown_at": "TEXT",
    "plausibility_later": "INTEGER",
    "comparison_elapsed_seconds": "REAL",
    "reasoning_elapsed_seconds": "REAL",
    "is_attention_check": "INTEGER NOT NULL DEFAULT 0",
    "attention_instruction": "TEXT NOT NULL DEFAULT ''",
    "attention_expected_detail": "INTEGER",
    "attention_expected_empathy": "INTEGER",
    "attention_detail_correct": "INTEGER",
    "attention_empathy_correct": "INTEGER",
    "attention_check_passed": "INTEGER",
}


def ensure_columns(
    conn: sqlite3.Connection,
    table: str,
    definitions: dict[str, str],
) -> None:
    existing = {
        row["name"]
        for row in conn.execute(f"PRAGMA table_info({table})").fetchall()
    }
    for column, definition in definitions.items():
        if column not in existing:
            conn.execute(
                f"ALTER TABLE {table} ADD COLUMN {column} {definition}"
            )


def migrate_schema(conn: sqlite3.Connection) -> None:
    ensure_columns(conn, "pairs", PAIR_MIGRATION_COLUMNS)
    ensure_columns(conn, "participants", PARTICIPANT_MIGRATION_COLUMNS)
    ensure_columns(conn, "assignments", ASSIGNMENT_MIGRATION_COLUMNS)

    # Ratings created by version 1.0 were already final submissions. Preserve
    # them as completed comparison-stage records, leaving plausibility blank.
    conn.execute(
        """
        UPDATE assignments
        SET comparison_submitted_at = submitted_at
        WHERE submitted_at IS NOT NULL
          AND comparison_submitted_at IS NULL
        """
    )
    conn.execute(
        """
        UPDATE assignments
        SET comparison_elapsed_seconds = elapsed_seconds
        WHERE elapsed_seconds IS NOT NULL
          AND comparison_elapsed_seconds IS NULL
        """
    )


@contextmanager
def connect() -> Iterator[sqlite3.Connection]:
    settings.database_path.parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(settings.database_path, timeout=30)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA foreign_keys = ON")
    conn.execute("PRAGMA journal_mode = WAL")
    conn.execute("PRAGMA synchronous = NORMAL")
    conn.execute("PRAGMA busy_timeout = 30000")
    try:
        yield conn
    finally:
        conn.close()


def get_meta(conn: sqlite3.Connection, key: str) -> str | None:
    row = conn.execute("SELECT value FROM meta WHERE key = ?", (key,)).fetchone()
    return row["value"] if row else None


def set_meta(conn: sqlite3.Connection, key: str, value: str) -> None:
    conn.execute(
        """
        INSERT INTO meta(key, value) VALUES (?, ?)
        ON CONFLICT(key) DO UPDATE SET value = excluded.value
        """,
        (key, value),
    )


def set_setting(conn: sqlite3.Connection, key: str, value: str) -> None:
    conn.execute(
        """
        INSERT INTO study_settings(key, value, updated_at)
        VALUES (?, ?, ?)
        ON CONFLICT(key) DO UPDATE SET
            value = excluded.value,
            updated_at = excluded.updated_at
        """,
        (key, value, utc_now()),
    )


def get_setting(conn: sqlite3.Connection, key: str, default: str) -> str:
    row = conn.execute(
        "SELECT value FROM study_settings WHERE key = ?",
        (key,),
    ).fetchone()
    return row["value"] if row else default


def get_all_settings(conn: sqlite3.Connection) -> dict[str, Any]:
    comparisons = int(
        get_setting(
            conn,
            "comparisons_per_participant",
            str(settings.comparisons_default),
        )
    )
    transitions = [
        item
        for item in get_setting(
            conn,
            "active_transitions",
            ",".join(settings.active_transitions_default),
        ).split(",")
        if item in VALID_TRANSITIONS
    ]
    if not transitions:
        transitions = list(VALID_TRANSITIONS)
    attention_checks = int(
        get_setting(
            conn,
            "attention_checks_per_participant",
            str(settings.attention_checks_default),
        )
    )
    attention_checks = max(0, min(MAX_ATTENTION_CHECKS, attention_checks))
    study_open = get_setting(
        conn,
        "study_open",
        "1" if settings.study_open_default else "0",
    ) == "1"
    return {
        "comparisons_per_participant": comparisons,
        "attention_checks_per_participant": attention_checks,
        "active_transitions": transitions,
        "study_open": study_open,
    }


def seed_attention_pair_pool(
    conn: sqlite3.Connection,
    regular_pairs: list[PairImport],
) -> None:
    """Create reusable display-only pairs for instructed-response checks.

    The pool copies real pair content so attention checks retain the same visual
    and linguistic structure as substantive comparisons. These rows are never
    selected as substantive data and are identified by transition='attention'.
    """
    if not regular_pairs:
        return

    columns = [
        row["name"] for row in conn.execute("PRAGMA table_info(pairs)").fetchall()
    ]
    quoted_columns = ", ".join(f'"{column}"' for column in columns)
    expressions: list[str] = []
    for column in columns:
        if column == "pair_id":
            expressions.append("?")
        elif column == "transition":
            expressions.append("?")
        elif column in {
            "original_review_match_status",
            "original_level_of_detail",
            "original_level_of_empathy",
            "original_frequency_of_use",
        }:
            expressions.append("''")
        else:
            expressions.append(f'"{column}"')

    sql = (
        f"INSERT OR IGNORE INTO pairs ({quoted_columns}) "
        f"SELECT {', '.join(expressions)} FROM pairs WHERE pair_id = ?"
    )
    for index in range(ATTENTION_PAIR_POOL_SIZE):
        base_pair = regular_pairs[index % len(regular_pairs)]
        attention_pair_id = f"attention-check-{index + 1:03d}"
        conn.execute(
            sql,
            (attention_pair_id, ATTENTION_TRANSITION, base_pair.pair_id),
        )


def initialize_database() -> dict[str, Any]:
    if not settings.explanations_csv.exists():
        raise RuntimeError(
            f"Explanations CSV not found: {settings.explanations_csv}"
        )

    current_hash = file_hash([settings.explanations_csv, settings.feedback_csv])
    explanations = load_explanations(settings.explanations_csv)
    feedback = load_feedback(settings.feedback_csv)
    pairs, issues = build_pairs(explanations, feedback)

    with connect() as conn:
        conn.executescript(SCHEMA)
        migrate_schema(conn)
        stored_hash = get_meta(conn, "dataset_sha256")
        participant_count = conn.execute(
            "SELECT COUNT(*) AS n FROM participants"
        ).fetchone()["n"]

        if stored_hash and stored_hash != current_hash and participant_count:
            raise RuntimeError(
                "The input CSV files changed after participant data was collected. "
                "Use a new DATABASE_PATH or restore the original CSV files to "
                "avoid mixing datasets."
            )

        if stored_hash != current_hash and not participant_count:
            conn.execute("DELETE FROM pairs")

        # Upsert every pair on every startup. This lets application upgrades add
        # newly imported context/reasoning fields without changing the source
        # dataset hash or deleting existing participant assignments.
        for pair in pairs:
            conn.execute(
                """
                INSERT INTO pairs(
                    pair_id, dataset_sha256, source_participant_id,
                    from_session, to_session, transition,
                    event_criticality_code, event_criticality_label,
                    traffic_density_code, traffic_density_label,
                    road_type_code, road_type_label,
                    earlier_incident_id, later_incident_id,
                    earlier_incident_type, later_incident_type,
                    earlier_incident_description, later_incident_description,
                    earlier_technical_details, later_technical_details,
                    earlier_constraints, later_constraints,
                    earlier_previous_session_history,
                    later_previous_session_history,
                    earlier_matching_history_json,
                    later_matching_history_json,
                    earlier_explanation, later_explanation,
                    earlier_instruction, later_instruction,
                    earlier_type_audio, later_type_audio,
                    earlier_response_audio_path, later_response_audio_path,
                    earlier_reasoning, later_reasoning,
                    earlier_user_prompt, later_user_prompt,
                    original_review_match_status,
                    original_level_of_detail,
                    original_level_of_empathy,
                    original_frequency_of_use
                ) VALUES (
                    ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,
                    ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,
                    ?, ?, ?, ?, ?, ?
                )
                ON CONFLICT(pair_id) DO UPDATE SET
                    dataset_sha256 = excluded.dataset_sha256,
                    source_participant_id = excluded.source_participant_id,
                    from_session = excluded.from_session,
                    to_session = excluded.to_session,
                    transition = excluded.transition,
                    event_criticality_code = excluded.event_criticality_code,
                    event_criticality_label = excluded.event_criticality_label,
                    traffic_density_code = excluded.traffic_density_code,
                    traffic_density_label = excluded.traffic_density_label,
                    road_type_code = excluded.road_type_code,
                    road_type_label = excluded.road_type_label,
                    earlier_incident_id = excluded.earlier_incident_id,
                    later_incident_id = excluded.later_incident_id,
                    earlier_incident_type = excluded.earlier_incident_type,
                    later_incident_type = excluded.later_incident_type,
                    earlier_incident_description = excluded.earlier_incident_description,
                    later_incident_description = excluded.later_incident_description,
                    earlier_technical_details = excluded.earlier_technical_details,
                    later_technical_details = excluded.later_technical_details,
                    earlier_constraints = excluded.earlier_constraints,
                    later_constraints = excluded.later_constraints,
                    earlier_previous_session_history = excluded.earlier_previous_session_history,
                    later_previous_session_history = excluded.later_previous_session_history,
                    earlier_matching_history_json = excluded.earlier_matching_history_json,
                    later_matching_history_json = excluded.later_matching_history_json,
                    earlier_explanation = excluded.earlier_explanation,
                    later_explanation = excluded.later_explanation,
                    earlier_instruction = excluded.earlier_instruction,
                    later_instruction = excluded.later_instruction,
                    earlier_type_audio = excluded.earlier_type_audio,
                    later_type_audio = excluded.later_type_audio,
                    earlier_response_audio_path = excluded.earlier_response_audio_path,
                    later_response_audio_path = excluded.later_response_audio_path,
                    earlier_reasoning = excluded.earlier_reasoning,
                    later_reasoning = excluded.later_reasoning,
                    earlier_user_prompt = excluded.earlier_user_prompt,
                    later_user_prompt = excluded.later_user_prompt,
                    original_review_match_status = excluded.original_review_match_status,
                    original_level_of_detail = excluded.original_level_of_detail,
                    original_level_of_empathy = excluded.original_level_of_empathy,
                    original_frequency_of_use = excluded.original_frequency_of_use
                """,
                (
                    pair.pair_id,
                    current_hash,
                    pair.source_participant_id,
                    pair.from_session,
                    pair.to_session,
                    pair.transition,
                    pair.criticality,
                    CRITICALITY_LABELS.get(pair.criticality, pair.criticality),
                    pair.density,
                    DENSITY_LABELS.get(pair.density, pair.density),
                    pair.road_type,
                    ROAD_LABELS.get(pair.road_type, pair.road_type),
                    pair.earlier.incident_id,
                    pair.later.incident_id,
                    pair.earlier.incident_type,
                    pair.later.incident_type,
                    pair.earlier.incident_description,
                    pair.later.incident_description,
                    pair.earlier.technical_details,
                    pair.later.technical_details,
                    pair.earlier.constraints,
                    pair.later.constraints,
                    pair.earlier.previous_session_history,
                    pair.later.previous_session_history,
                    pair.earlier.matching_history_json,
                    pair.later.matching_history_json,
                    pair.earlier.explanation,
                    pair.later.explanation,
                    pair.earlier.instruction,
                    pair.later.instruction,
                    int(pair.earlier.type_audio),
                    int(pair.later.type_audio),
                    pair.earlier.response_audio_path,
                    pair.later.response_audio_path,
                    pair.earlier.reasoning,
                    pair.later.reasoning,
                    pair.earlier.user_prompt,
                    pair.later.user_prompt,
                    pair.review_match_status,
                    pair.original_level_of_detail,
                    pair.original_level_of_empathy,
                    pair.original_frequency_of_use,
                ),
            )

        seed_attention_pair_pool(conn, pairs)

        set_meta(conn, "dataset_sha256", current_hash)
        set_meta(conn, "app_version", APP_VERSION)

        # Seed configurable settings only if they do not exist yet.
        for key, value in (
            ("comparisons_per_participant", str(settings.comparisons_default)),
            ("attention_checks_per_participant", str(settings.attention_checks_default)),
            ("active_transitions", ",".join(settings.active_transitions_default)),
            ("study_open", "1" if settings.study_open_default else "0"),
        ):
            conn.execute(
                """
                INSERT OR IGNORE INTO study_settings(key, value, updated_at)
                VALUES (?, ?, ?)
                """,
                (key, value, utc_now()),
            )
        conn.commit()

        final_pair_count = conn.execute(
            "SELECT COUNT(*) AS n FROM pairs WHERE transition IN ('1-2', '2-3')"
        ).fetchone()["n"]

    return {
        "dataset_sha256": current_hash,
        "pair_count": final_pair_count,
        "import_issues": issues,
    }


def get_dataset_hash() -> str:
    with connect() as conn:
        return get_meta(conn, "dataset_sha256") or ""


def get_public_study_status() -> dict[str, Any]:
    with connect() as conn:
        config = get_all_settings(conn)
        active = config["active_transitions"]
        placeholders = ",".join("?" for _ in active)
        pair_count = conn.execute(
            f"SELECT COUNT(*) AS n FROM pairs WHERE transition IN ({placeholders})",
            active,
        ).fetchone()["n"]
        requested = config["comparisons_per_participant"]
        actual = pair_count if requested == 0 else min(requested, pair_count)
        return {
            **config,
            "available_pair_count": pair_count,
            "comparisons_for_new_participant": actual,
            "attention_checks_for_new_participant": config[
                "attention_checks_per_participant"
            ],
            "part1_items_for_new_participant": (
                actual + config["attention_checks_per_participant"]
            ),
        }


def _balanced_candidates(
    conn: sqlite3.Connection,
    active_transitions: list[str],
) -> dict[str, list[sqlite3.Row]]:
    placeholders = ",".join("?" for _ in active_transitions)
    rows = conn.execute(
        f"""
        SELECT
            p.*,
            COUNT(a.assignment_id) AS assignment_count,
            COALESCE(SUM(CASE WHEN a.left_is_later = 1 THEN 1 ELSE 0 END), 0)
                AS later_left_count,
            COALESCE(SUM(CASE WHEN a.left_is_later = 0 THEN 1 ELSE 0 END), 0)
                AS earlier_left_count
        FROM pairs p
        LEFT JOIN assignments a ON a.pair_id = p.pair_id
        WHERE p.transition IN ({placeholders})
        GROUP BY p.pair_id
        """,
        active_transitions,
    ).fetchall()

    rng = secrets.SystemRandom()
    grouped: dict[str, list[sqlite3.Row]] = defaultdict(list)
    by_transition_count: dict[str, dict[int, list[sqlite3.Row]]] = defaultdict(
        lambda: defaultdict(list)
    )
    for row in rows:
        by_transition_count[row["transition"]][row["assignment_count"]].append(row)

    for transition, count_groups in by_transition_count.items():
        ordered: list[sqlite3.Row] = []
        for count in sorted(count_groups):
            group = count_groups[count]
            rng.shuffle(group)
            ordered.extend(group)
        grouped[transition] = ordered
    return grouped


def _choose_pairs(
    conn: sqlite3.Connection,
    target: int,
    active_transitions: list[str],
) -> list[sqlite3.Row]:
    grouped = _balanced_candidates(conn, active_transitions)
    total_available = sum(len(values) for values in grouped.values())
    target = min(target, total_available)
    rng = secrets.SystemRandom()
    selected: list[sqlite3.Row] = []
    transition_order = [t for t in active_transitions if grouped.get(t)]

    # Round-robin across transitions, shuffling the cycle order. Within each
    # transition, the least-assigned pairs are first.
    while len(selected) < target and transition_order:
        rng.shuffle(transition_order)
        next_order: list[str] = []
        for transition in transition_order:
            candidates = grouped[transition]
            if candidates and len(selected) < target:
                selected.append(candidates.pop(0))
            if candidates:
                next_order.append(transition)
        transition_order = next_order

    rng.shuffle(selected)
    return selected


def attention_rating_label(value: int, dimension: str) -> str:
    if dimension not in {"detail", "empathy"}:
        raise ValueError("Unknown attention-check dimension.")
    adjective = "detail" if dimension == "detail" else "empathy"
    labels = {
        -3: f"Response A much higher {adjective}",
        -2: f"Response A higher {adjective}",
        -1: f"Response A slightly higher {adjective}",
        0: "About equal",
        1: f"Response B slightly higher {adjective}",
        2: f"Response B higher {adjective}",
        3: f"Response B much higher {adjective}",
    }
    return labels[value]


def build_attention_instruction(detail: int, empathy: int) -> str:
    return (
        "Instruction for this comparison: to confirm that you are reading the "
        "question carefully, set the Detail slider to ‘"
        f"{attention_rating_label(detail, 'detail')}’ and set the Empathy "
        "slider to ‘"
        f"{attention_rating_label(empathy, 'empathy')}’."
    )


def create_participant_and_assignments() -> sqlite3.Row:
    participant_id = str(uuid.uuid4())
    resume_code = generate_resume_code()
    created_at = utc_now()
    rng = secrets.SystemRandom()

    with connect() as conn:
        conn.execute("BEGIN IMMEDIATE")
        config = get_all_settings(conn)
        if not config["study_open"]:
            conn.rollback()
            raise PermissionError("The study is currently closed.")

        active_transitions = config["active_transitions"]
        placeholders = ",".join("?" for _ in active_transitions)
        available = conn.execute(
            f"SELECT COUNT(*) AS n FROM pairs WHERE transition IN ({placeholders})",
            active_transitions,
        ).fetchone()["n"]
        requested = config["comparisons_per_participant"]
        target = available if requested == 0 else min(requested, available)
        attention_target = int(config["attention_checks_per_participant"])
        if target < 1:
            conn.rollback()
            raise RuntimeError("No study pairs are available.")
        if attention_target < 0 or attention_target > MAX_ATTENTION_CHECKS:
            conn.rollback()
            raise RuntimeError(
                f"Attention-check count must be between 0 and {MAX_ATTENTION_CHECKS}."
            )

        conn.execute(
            """
            INSERT INTO participants(
                participant_id, resume_code, study_id, consent_version,
                created_at, consented_at, comparisons_target,
                attention_checks_target, active_transitions
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
            """,
            (
                participant_id,
                resume_code,
                settings.study_id,
                settings.consent_version,
                created_at,
                created_at,
                target,
                attention_target,
                ",".join(active_transitions),
            ),
        )

        assignment_specs: list[dict[str, Any]] = []
        selected = _choose_pairs(conn, target, active_transitions)
        for pair in selected:
            later_count = int(pair["later_left_count"])
            earlier_count = int(pair["earlier_left_count"])
            if later_count < earlier_count:
                left_is_later = 1
            elif later_count > earlier_count:
                left_is_later = 0
            else:
                left_is_later = int(rng.choice([False, True]))
            assignment_specs.append(
                {
                    "pair_id": pair["pair_id"],
                    "left_is_later": left_is_later,
                    "is_attention_check": 0,
                    "attention_instruction": "",
                    "attention_expected_detail": None,
                    "attention_expected_empathy": None,
                }
            )

        if attention_target:
            attention_pairs = conn.execute(
                "SELECT * FROM pairs WHERE transition = ?",
                (ATTENTION_TRANSITION,),
            ).fetchall()
            if len(attention_pairs) < attention_target:
                conn.rollback()
                raise RuntimeError("Not enough attention-check templates are available.")
            attention_pairs = list(attention_pairs)
            rng.shuffle(attention_pairs)

            rating_combinations = [
                (detail, empathy)
                for detail in range(-3, 4)
                for empathy in range(-3, 4)
                if (detail, empathy) != (0, 0)
            ]
            rng.shuffle(rating_combinations)

            for index in range(attention_target):
                expected_detail, expected_empathy = rating_combinations[index]
                assignment_specs.append(
                    {
                        "pair_id": attention_pairs[index]["pair_id"],
                        "left_is_later": int(rng.choice([False, True])),
                        "is_attention_check": 1,
                        "attention_instruction": build_attention_instruction(
                            expected_detail,
                            expected_empathy,
                        ),
                        "attention_expected_detail": expected_detail,
                        "attention_expected_empathy": expected_empathy,
                    }
                )

        # Mix instructed-response checks into the comparison block at random.
        # The plausibility block later contains only substantive comparisons.
        rng.shuffle(assignment_specs)
        for trial_number, spec in enumerate(assignment_specs, start=1):
            conn.execute(
                """
                INSERT INTO assignments(
                    assignment_id, participant_id, pair_id, trial_number,
                    left_is_later, assigned_at, is_attention_check,
                    attention_instruction, attention_expected_detail,
                    attention_expected_empathy
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    str(uuid.uuid4()),
                    participant_id,
                    spec["pair_id"],
                    trial_number,
                    spec["left_is_later"],
                    created_at,
                    spec["is_attention_check"],
                    spec["attention_instruction"],
                    spec["attention_expected_detail"],
                    spec["attention_expected_empathy"],
                ),
            )
        conn.commit()
        return conn.execute(
            "SELECT * FROM participants WHERE participant_id = ?",
            (participant_id,),
        ).fetchone()


def get_participant(participant_id: str) -> sqlite3.Row | None:
    with connect() as conn:
        return conn.execute(
            "SELECT * FROM participants WHERE participant_id = ?",
            (participant_id,),
        ).fetchone()


def get_participant_by_resume_code(code: str) -> sqlite3.Row | None:
    with connect() as conn:
        return conn.execute(
            "SELECT * FROM participants WHERE resume_code = ?",
            (code.strip().upper(),),
        ).fetchone()


def get_progress(participant_id: str) -> dict[str, Any]:
    with connect() as conn:
        row = conn.execute(
            """
            SELECT
                COUNT(*) AS comparison_total,
                SUM(CASE WHEN is_attention_check = 0 THEN 1 ELSE 0 END)
                    AS regular_total,
                SUM(CASE WHEN is_attention_check = 1 THEN 1 ELSE 0 END)
                    AS attention_total,
                SUM(CASE WHEN comparison_submitted_at IS NOT NULL THEN 1 ELSE 0 END)
                    AS comparisons_completed,
                SUM(CASE WHEN is_attention_check = 0
                          AND comparison_submitted_at IS NOT NULL THEN 1 ELSE 0 END)
                    AS regular_comparisons_completed,
                SUM(CASE WHEN is_attention_check = 1
                          AND comparison_submitted_at IS NOT NULL THEN 1 ELSE 0 END)
                    AS attention_checks_completed,
                SUM(CASE WHEN is_attention_check = 1
                          AND attention_check_passed = 1 THEN 1 ELSE 0 END)
                    AS attention_checks_passed,
                SUM(CASE WHEN is_attention_check = 0
                          AND submitted_at IS NOT NULL THEN 1 ELSE 0 END)
                    AS plausibility_completed
            FROM assignments
            WHERE participant_id = ?
            """,
            (participant_id,),
        ).fetchone()
        comparison_total = int(row["comparison_total"] or 0)
        regular_total = int(row["regular_total"] or 0)
        attention_total = int(row["attention_total"] or 0)
        comparisons_completed = int(row["comparisons_completed"] or 0)
        regular_comparisons_completed = int(
            row["regular_comparisons_completed"] or 0
        )
        attention_checks_completed = int(row["attention_checks_completed"] or 0)
        attention_checks_passed = int(row["attention_checks_passed"] or 0)
        plausibility_completed = int(row["plausibility_completed"] or 0)
        return {
            # `total` remains the number of substantive comparison/plausibility
            # pairs for backward-compatible completion-page logic.
            "total": regular_total,
            "regular_total": regular_total,
            "comparison_total": comparison_total,
            "attention_total": attention_total,
            "comparisons_completed": comparisons_completed,
            "regular_comparisons_completed": regular_comparisons_completed,
            "attention_checks_completed": attention_checks_completed,
            "attention_checks_passed": attention_checks_passed,
            "plausibility_completed": plausibility_completed,
            "completed": plausibility_completed,
            "phase": (
                "comparison"
                if comparisons_completed < comparison_total
                else "plausibility"
                if plausibility_completed < regular_total
                else "complete"
            ),
        }


def _joined_assignment_by_id(
    conn: sqlite3.Connection,
    assignment_id: str,
) -> sqlite3.Row | None:
    return conn.execute(
        """
        SELECT a.*, p.*
        FROM assignments a
        JOIN pairs p ON p.pair_id = a.pair_id
        WHERE a.assignment_id = ?
        """,
        (assignment_id,),
    ).fetchone()


def get_current_trial(participant_id: str) -> sqlite3.Row | None:
    """Return the next task using a strict two-block study sequence.

    Every blinded comparison is completed first. Only when no comparisons
    remain does the participant enter the plausibility/reasoning block.
    """
    with connect() as conn:
        conn.execute("BEGIN IMMEDIATE")

        # Stage 1: all detail/empathy comparisons, in assigned random order.
        row = conn.execute(
            """
            SELECT a.*, p.*
            FROM assignments a
            JOIN pairs p ON p.pair_id = a.pair_id
            WHERE a.participant_id = ?
              AND a.comparison_submitted_at IS NULL
            ORDER BY a.trial_number
            LIMIT 1
            """,
            (participant_id,),
        ).fetchone()
        phase = "comparison"

        # Stage 2: after all comparisons, review the same assigned outputs.
        if row is None:
            row = conn.execute(
                """
                SELECT a.*, p.*
                FROM assignments a
                JOIN pairs p ON p.pair_id = a.pair_id
                WHERE a.participant_id = ?
                  AND a.is_attention_check = 0
                  AND a.comparison_submitted_at IS NOT NULL
                  AND a.submitted_at IS NULL
                ORDER BY a.trial_number
                LIMIT 1
                """,
                (participant_id,),
            ).fetchone()
            phase = "plausibility"

        if row is None:
            participant = conn.execute(
                "SELECT completed_at FROM participants WHERE participant_id = ?",
                (participant_id,),
            ).fetchone()
            if participant and not participant["completed_at"]:
                conn.execute(
                    "UPDATE participants SET completed_at = ? WHERE participant_id = ?",
                    (utc_now(), participant_id),
                )
            conn.commit()
            return None

        if phase == "comparison" and not row["shown_at"]:
            conn.execute(
                "UPDATE assignments SET shown_at = ? WHERE assignment_id = ?",
                (utc_now(), row["assignment_id"]),
            )
            row = _joined_assignment_by_id(conn, row["assignment_id"])
        elif phase == "plausibility" and not row["reasoning_shown_at"]:
            conn.execute(
                "UPDATE assignments SET reasoning_shown_at = ? WHERE assignment_id = ?",
                (utc_now(), row["assignment_id"]),
            )
            row = _joined_assignment_by_id(conn, row["assignment_id"])

        conn.commit()
        return row


def all_comparisons_complete(participant_id: str) -> bool:
    with connect() as conn:
        remaining = conn.execute(
            """
            SELECT COUNT(*) AS n
            FROM assignments
            WHERE participant_id = ?
              AND comparison_submitted_at IS NULL
            """,
            (participant_id,),
        ).fetchone()["n"]
        return int(remaining) == 0


def submit_comparison_rating(
    participant_id: str,
    assignment_id: str,
    detail_raw: int,
    empathy_raw: int,
    elapsed_seconds: float,
) -> dict[str, Any]:
    if detail_raw not in range(-3, 4) or empathy_raw not in range(-3, 4):
        raise ValueError("Ratings must be integers from -3 through 3.")
    if elapsed_seconds < 0 or elapsed_seconds > 60 * 60 * 24:
        raise ValueError("Invalid elapsed time.")

    rated_at = utc_now()
    with connect() as conn:
        conn.execute("BEGIN IMMEDIATE")
        assignment = conn.execute(
            """
            SELECT * FROM assignments
            WHERE assignment_id = ? AND participant_id = ?
            """,
            (assignment_id, participant_id),
        ).fetchone()
        if assignment is None:
            conn.rollback()
            raise LookupError("Trial not found.")

        if assignment["comparison_submitted_at"]:
            remaining = conn.execute(
                """
                SELECT COUNT(*) AS n FROM assignments
                WHERE participant_id = ?
                  AND comparison_submitted_at IS NULL
                """,
                (participant_id,),
            ).fetchone()["n"]
            conn.commit()
            return {
                "already_submitted": True,
                "phase": "comparison" if remaining else "plausibility",
                "comparisons_remaining": int(remaining),
            }

        next_assignment = conn.execute(
            """
            SELECT assignment_id FROM assignments
            WHERE participant_id = ?
              AND comparison_submitted_at IS NULL
            ORDER BY trial_number
            LIMIT 1
            """,
            (participant_id,),
        ).fetchone()
        if not next_assignment or next_assignment["assignment_id"] != assignment_id:
            conn.rollback()
            raise ValueError("This is not the current comparison.")

        elapsed = round(float(elapsed_seconds), 3)
        if bool(assignment["is_attention_check"]):
            expected_detail = assignment["attention_expected_detail"]
            expected_empathy = assignment["attention_expected_empathy"]
            if expected_detail is None or expected_empathy is None:
                conn.rollback()
                raise RuntimeError("Attention-check answer key is missing.")
            detail_correct = int(detail_raw == int(expected_detail))
            empathy_correct = int(empathy_raw == int(expected_empathy))
            passed = int(detail_correct == 1 and empathy_correct == 1)
            conn.execute(
                """
                UPDATE assignments
                SET comparison_submitted_at = ?,
                    submitted_at = ?,
                    detail_raw_left_to_right = ?,
                    empathy_raw_left_to_right = ?,
                    comparison_elapsed_seconds = ?,
                    elapsed_seconds = ?,
                    attention_detail_correct = ?,
                    attention_empathy_correct = ?,
                    attention_check_passed = ?
                WHERE assignment_id = ?
                """,
                (
                    rated_at,
                    rated_at,
                    detail_raw,
                    empathy_raw,
                    elapsed,
                    elapsed,
                    detail_correct,
                    empathy_correct,
                    passed,
                    assignment_id,
                ),
            )
        else:
            conn.execute(
                """
                UPDATE assignments
                SET comparison_submitted_at = ?,
                    detail_raw_left_to_right = ?,
                    empathy_raw_left_to_right = ?,
                    comparison_elapsed_seconds = ?,
                    elapsed_seconds = ?
                WHERE assignment_id = ?
                """,
                (
                    rated_at,
                    detail_raw,
                    empathy_raw,
                    elapsed,
                    elapsed,
                    assignment_id,
                ),
            )

        remaining = conn.execute(
            """
            SELECT COUNT(*) AS n FROM assignments
            WHERE participant_id = ?
              AND comparison_submitted_at IS NULL
            """,
            (participant_id,),
        ).fetchone()["n"]
        conn.commit()
        return {
            "already_submitted": False,
            "phase": "comparison" if remaining else "plausibility",
            "comparisons_remaining": int(remaining),
        }


def submit_plausibility_rating(
    participant_id: str,
    assignment_id: str,
    plausibility_later: int,
    elapsed_seconds: float,
) -> dict[str, Any]:
    if plausibility_later not in range(1, 8):
        raise ValueError("Plausibility must be an integer from 1 through 7.")
    if elapsed_seconds < 0 or elapsed_seconds > 60 * 60 * 24:
        raise ValueError("Invalid elapsed time.")

    submitted_at = utc_now()
    with connect() as conn:
        conn.execute("BEGIN IMMEDIATE")

        comparisons_remaining = conn.execute(
            """
            SELECT COUNT(*) AS n FROM assignments
            WHERE participant_id = ?
              AND comparison_submitted_at IS NULL
            """,
            (participant_id,),
        ).fetchone()["n"]
        if comparisons_remaining:
            conn.rollback()
            raise ValueError(
                "Complete all blinded comparisons before plausibility review."
            )

        assignment = conn.execute(
            """
            SELECT * FROM assignments
            WHERE assignment_id = ? AND participant_id = ?
            """,
            (assignment_id, participant_id),
        ).fetchone()
        if assignment is None:
            conn.rollback()
            raise LookupError("Trial not found.")
        if bool(assignment["is_attention_check"]):
            conn.rollback()
            raise ValueError("Attention checks do not have a plausibility stage.")
        if assignment["submitted_at"]:
            conn.commit()
            return {"already_submitted": True}
        if not assignment["comparison_submitted_at"]:
            conn.rollback()
            raise ValueError("Complete the blinded comparison first.")

        next_assignment = conn.execute(
            """
            SELECT assignment_id FROM assignments
            WHERE participant_id = ?
              AND is_attention_check = 0
              AND comparison_submitted_at IS NOT NULL
              AND submitted_at IS NULL
            ORDER BY trial_number
            LIMIT 1
            """,
            (participant_id,),
        ).fetchone()
        if not next_assignment or next_assignment["assignment_id"] != assignment_id:
            conn.rollback()
            raise ValueError("This is not the current plausibility review.")

        comparison_elapsed = float(
            assignment["comparison_elapsed_seconds"] or 0.0
        )
        reasoning_elapsed = round(float(elapsed_seconds), 3)
        conn.execute(
            """
            UPDATE assignments
            SET submitted_at = ?,
                plausibility_later = ?,
                reasoning_elapsed_seconds = ?,
                elapsed_seconds = ?
            WHERE assignment_id = ?
            """,
            (
                submitted_at,
                plausibility_later,
                reasoning_elapsed,
                round(comparison_elapsed + reasoning_elapsed, 3),
                assignment_id,
            ),
        )

        remaining = conn.execute(
            """
            SELECT COUNT(*) AS n FROM assignments
            WHERE participant_id = ?
              AND is_attention_check = 0
              AND submitted_at IS NULL
            """,
            (participant_id,),
        ).fetchone()["n"]
        if remaining == 0:
            conn.execute(
                "UPDATE participants SET completed_at = ? WHERE participant_id = ?",
                (submitted_at, participant_id),
            )
        conn.commit()
        return {"already_submitted": False, "remaining": int(remaining)}



def get_later_audio_reference(
    participant_id: str,
    assignment_id: str,
) -> sqlite3.Row | None:
    with connect() as conn:
        return conn.execute(
            """
            SELECT
                a.assignment_id,
                a.comparison_submitted_at,
                p.source_participant_id,
                p.to_session,
                p.later_response_audio_path,
                p.later_type_audio
            FROM assignments a
            JOIN pairs p ON p.pair_id = a.pair_id
            WHERE a.assignment_id = ? AND a.participant_id = ?
              AND a.is_attention_check = 0
            """,
            (assignment_id, participant_id),
        ).fetchone()


def raw_label(value: int) -> str:
    return {
        -3: "A much higher",
        -2: "A higher",
        -1: "A slightly higher",
        0: "About equal",
        1: "B slightly higher",
        2: "B higher",
        3: "B much higher",
    }[value]


def preferred_session(normalized: int, from_session: int, to_session: int) -> str:
    if normalized > 0:
        return str(to_session)
    if normalized < 0:
        return str(from_session)
    return "equal"


EXPORT_FIELDS = [
    "study_id",
    "app_version",
    "dataset_sha256",
    "participant_id",
    "resume_code",
    "participant_created_at",
    "participant_completed_at",
    "comparisons_target",
    "attention_checks_target",
    "participant_active_transitions",
    "participant_attention_checks_completed",
    "participant_attention_checks_passed",
    "participant_attention_pass_rate",
    "assignment_id",
    "trial_number",
    "pair_id",
    "trial_completion_status",
    "is_attention_check",
    "include_in_substantive_analysis",
    "attention_instruction",
    "attention_expected_detail",
    "attention_expected_empathy",
    "attention_expected_detail_label",
    "attention_expected_empathy_label",
    "attention_detail_correct",
    "attention_empathy_correct",
    "attention_check_passed",
    "assigned_at",
    "shown_at",
    "comparison_submitted_at",
    "reasoning_shown_at",
    "submitted_at",
    "comparison_elapsed_seconds",
    "reasoning_elapsed_seconds",
    "elapsed_seconds",
    "source_participant_id",
    "from_session",
    "to_session",
    "transition",
    "event_criticality_code",
    "event_criticality_label",
    "traffic_density_code",
    "traffic_density_label",
    "road_type_code",
    "road_type_label",
    "left_is_later",
    "left_session",
    "right_session",
    "left_incident_id",
    "right_incident_id",
    "left_incident_type",
    "right_incident_type",
    "left_incident_description",
    "right_incident_description",
    "left_technical_details",
    "right_technical_details",
    "left_constraints",
    "right_constraints",
    "left_previous_session_history",
    "right_previous_session_history",
    "left_matching_previous_feedback_json",
    "right_matching_previous_feedback_json",
    "left_explanation",
    "right_explanation",
    "left_instruction",
    "right_instruction",
    "left_original_type_audio",
    "right_original_type_audio",
    "left_response_audio_path",
    "right_response_audio_path",
    "left_reasoning",
    "right_reasoning",
    "left_user_prompt",
    "right_user_prompt",
    "reasoning_reviewed_side",
    "reasoning_reviewed_session",
    "plausibility_later",
    "plausibility_later_label",
    "detail_raw_left_to_right",
    "empathy_raw_left_to_right",
    "detail_raw_label",
    "empathy_raw_label",
    "detail_later_minus_earlier",
    "empathy_later_minus_earlier",
    "detail_preferred_session",
    "empathy_preferred_session",
    "detail_preference_strength",
    "empathy_preference_strength",
    "original_review_match_status",
    "original_level_of_detail",
    "original_level_of_empathy",
    "original_frequency_of_use",
]


def iter_export_rows() -> Iterator[dict[str, Any]]:
    with connect() as conn:
        dataset_hash = get_meta(conn, "dataset_sha256") or ""
        rows = conn.execute(
            """
            SELECT
                pt.participant_id,
                pt.resume_code,
                pt.study_id AS participant_study_id,
                pt.created_at AS participant_created_at,
                pt.completed_at AS participant_completed_at,
                pt.comparisons_target,
                pt.attention_checks_target,
                pt.active_transitions AS participant_active_transitions,
                (
                    SELECT COUNT(*) FROM assignments ac
                    WHERE ac.participant_id = pt.participant_id
                      AND ac.is_attention_check = 1
                      AND ac.comparison_submitted_at IS NOT NULL
                ) AS participant_attention_checks_completed,
                (
                    SELECT COUNT(*) FROM assignments ap
                    WHERE ap.participant_id = pt.participant_id
                      AND ap.is_attention_check = 1
                      AND ap.attention_check_passed = 1
                ) AS participant_attention_checks_passed,
                a.*,
                p.*
            FROM assignments a
            JOIN participants pt ON pt.participant_id = a.participant_id
            JOIN pairs p ON p.pair_id = a.pair_id
            WHERE a.comparison_submitted_at IS NOT NULL
               OR a.submitted_at IS NOT NULL
            ORDER BY pt.created_at, a.trial_number
            """
        ).fetchall()

    # StreamingResponse may resume the iterator on a different worker thread.
    # Finish the SQLite read and close the connection before yielding rows.
    for row in rows:
        is_attention = bool(row["is_attention_check"])
        left_is_later = bool(row["left_is_later"])
        if left_is_later:
            left_prefix, right_prefix = "later", "earlier"
            left_session, right_session = row["to_session"], row["from_session"]
        else:
            left_prefix, right_prefix = "earlier", "later"
            left_session, right_session = row["from_session"], row["to_session"]

        detail_raw = int(row["detail_raw_left_to_right"])
        empathy_raw = int(row["empathy_raw_left_to_right"])
        if is_attention:
            detail_norm: int | str = ""
            empathy_norm: int | str = ""
            detail_preferred = ""
            empathy_preferred = ""
            detail_strength: int | str = ""
            empathy_strength: int | str = ""
        else:
            multiplier = -1 if left_is_later else 1
            detail_norm = detail_raw * multiplier
            empathy_norm = empathy_raw * multiplier
            detail_preferred = preferred_session(
                int(detail_norm), row["from_session"], row["to_session"]
            )
            empathy_preferred = preferred_session(
                int(empathy_norm), row["from_session"], row["to_session"]
            )
            detail_strength = abs(int(detail_norm))
            empathy_strength = abs(int(empathy_norm))

        attention_completed = int(
            row["participant_attention_checks_completed"] or 0
        )
        attention_passed = int(
            row["participant_attention_checks_passed"] or 0
        )
        attention_pass_rate: float | str = (
            round(attention_passed / attention_completed, 6)
            if attention_completed
            else ""
        )

        plausibility_value = (
            "" if is_attention else (row["plausibility_later"] or "")
        )
        yield {
            "study_id": row["participant_study_id"],
            "app_version": APP_VERSION,
            "dataset_sha256": dataset_hash,
            "participant_id": row["participant_id"],
            "resume_code": row["resume_code"],
            "participant_created_at": row["participant_created_at"],
            "participant_completed_at": row["participant_completed_at"] or "",
            "comparisons_target": row["comparisons_target"],
            "attention_checks_target": row["attention_checks_target"],
            "participant_active_transitions": row["participant_active_transitions"],
            "participant_attention_checks_completed": attention_completed,
            "participant_attention_checks_passed": attention_passed,
            "participant_attention_pass_rate": attention_pass_rate,
            "assignment_id": row["assignment_id"],
            "trial_number": row["trial_number"],
            "pair_id": row["pair_id"],
            "trial_completion_status": (
                "attention_check_complete"
                if is_attention
                else "complete"
                if row["submitted_at"]
                else "plausibility_pending"
            ),
            "is_attention_check": int(is_attention),
            "include_in_substantive_analysis": int(not is_attention),
            "attention_instruction": row["attention_instruction"] or "",
            "attention_expected_detail": (
                row["attention_expected_detail"] if is_attention else ""
            ),
            "attention_expected_empathy": (
                row["attention_expected_empathy"] if is_attention else ""
            ),
            "attention_expected_detail_label": (
                attention_rating_label(
                    int(row["attention_expected_detail"]), "detail"
                )
                if is_attention and row["attention_expected_detail"] is not None
                else ""
            ),
            "attention_expected_empathy_label": (
                attention_rating_label(
                    int(row["attention_expected_empathy"]), "empathy"
                )
                if is_attention and row["attention_expected_empathy"] is not None
                else ""
            ),
            "attention_detail_correct": (
                row["attention_detail_correct"] if is_attention else ""
            ),
            "attention_empathy_correct": (
                row["attention_empathy_correct"] if is_attention else ""
            ),
            "attention_check_passed": (
                row["attention_check_passed"] if is_attention else ""
            ),
            "assigned_at": row["assigned_at"],
            "shown_at": row["shown_at"] or "",
            "comparison_submitted_at": row["comparison_submitted_at"] or "",
            "reasoning_shown_at": (
                "" if is_attention else (row["reasoning_shown_at"] or "")
            ),
            "submitted_at": row["submitted_at"] or "",
            "comparison_elapsed_seconds": row["comparison_elapsed_seconds"] or "",
            "reasoning_elapsed_seconds": (
                "" if is_attention else (row["reasoning_elapsed_seconds"] or "")
            ),
            "elapsed_seconds": row["elapsed_seconds"],
            "source_participant_id": row["source_participant_id"],
            "from_session": row["from_session"],
            "to_session": row["to_session"],
            "transition": row["transition"],
            "event_criticality_code": row["event_criticality_code"],
            "event_criticality_label": row["event_criticality_label"],
            "traffic_density_code": row["traffic_density_code"],
            "traffic_density_label": row["traffic_density_label"],
            "road_type_code": row["road_type_code"],
            "road_type_label": row["road_type_label"],
            "left_is_later": int(left_is_later),
            "left_session": left_session,
            "right_session": right_session,
            "left_incident_id": row[f"{left_prefix}_incident_id"],
            "right_incident_id": row[f"{right_prefix}_incident_id"],
            "left_incident_type": row[f"{left_prefix}_incident_type"],
            "right_incident_type": row[f"{right_prefix}_incident_type"],
            "left_incident_description": row[f"{left_prefix}_incident_description"],
            "right_incident_description": row[f"{right_prefix}_incident_description"],
            "left_technical_details": row[f"{left_prefix}_technical_details"],
            "right_technical_details": row[f"{right_prefix}_technical_details"],
            "left_constraints": row[f"{left_prefix}_constraints"],
            "right_constraints": row[f"{right_prefix}_constraints"],
            "left_previous_session_history": row[f"{left_prefix}_previous_session_history"],
            "right_previous_session_history": row[f"{right_prefix}_previous_session_history"],
            "left_matching_previous_feedback_json": row[f"{left_prefix}_matching_history_json"],
            "right_matching_previous_feedback_json": row[f"{right_prefix}_matching_history_json"],
            "left_explanation": row[f"{left_prefix}_explanation"],
            "right_explanation": row[f"{right_prefix}_explanation"],
            "left_instruction": row[f"{left_prefix}_instruction"],
            "right_instruction": row[f"{right_prefix}_instruction"],
            "left_original_type_audio": row[f"{left_prefix}_type_audio"],
            "right_original_type_audio": row[f"{right_prefix}_type_audio"],
            "left_response_audio_path": row[f"{left_prefix}_response_audio_path"],
            "right_response_audio_path": row[f"{right_prefix}_response_audio_path"],
            "left_reasoning": row[f"{left_prefix}_reasoning"],
            "right_reasoning": row[f"{right_prefix}_reasoning"],
            "left_user_prompt": row[f"{left_prefix}_user_prompt"],
            "right_user_prompt": row[f"{right_prefix}_user_prompt"],
            "reasoning_reviewed_side": (
                "" if is_attention else ("A" if left_is_later else "B")
            ),
            "reasoning_reviewed_session": (
                "" if is_attention else row["to_session"]
            ),
            "plausibility_later": plausibility_value,
            "plausibility_later_label": (
                ""
                if is_attention
                else {
                    1: "Completely illogical or implausible",
                    2: "Very implausible",
                    3: "Somewhat implausible",
                    4: "Neither implausible nor plausible",
                    5: "Somewhat plausible",
                    6: "Very plausible",
                    7: "Completely logical and plausible",
                }.get(row["plausibility_later"], "")
            ),
            "detail_raw_left_to_right": detail_raw,
            "empathy_raw_left_to_right": empathy_raw,
            "detail_raw_label": raw_label(detail_raw),
            "empathy_raw_label": raw_label(empathy_raw),
            "detail_later_minus_earlier": detail_norm,
            "empathy_later_minus_earlier": empathy_norm,
            "detail_preferred_session": detail_preferred,
            "empathy_preferred_session": empathy_preferred,
            "detail_preference_strength": detail_strength,
            "empathy_preference_strength": empathy_strength,
            "original_review_match_status": row["original_review_match_status"],
            "original_level_of_detail": row["original_level_of_detail"],
            "original_level_of_empathy": row["original_level_of_empathy"],
            "original_frequency_of_use": row["original_frequency_of_use"],
        }


def admin_dashboard_data() -> dict[str, Any]:
    with connect() as conn:
        config = get_all_settings(conn)
        stats = conn.execute(
            """
            SELECT
                (SELECT COUNT(*) FROM pairs
                 WHERE transition IN ('1-2', '2-3')) AS pairs,
                (SELECT COUNT(*) FROM participants) AS participants,
                (SELECT COUNT(*) FROM participants WHERE completed_at IS NOT NULL)
                    AS completed_participants,
                (SELECT COUNT(*) FROM assignments
                 WHERE is_attention_check = 0
                   AND comparison_submitted_at IS NOT NULL)
                    AS comparison_ratings,
                (SELECT COUNT(*) FROM assignments
                 WHERE is_attention_check = 0
                   AND submitted_at IS NOT NULL)
                    AS submitted_ratings,
                (SELECT COUNT(*) FROM assignments
                 WHERE is_attention_check = 0
                   AND comparison_submitted_at IS NOT NULL
                   AND submitted_at IS NULL)
                    AS pending_reasoning_ratings,
                (SELECT COUNT(*) FROM assignments
                 WHERE is_attention_check = 1
                   AND comparison_submitted_at IS NOT NULL)
                    AS attention_checks_completed,
                (SELECT COUNT(*) FROM assignments
                 WHERE is_attention_check = 1
                   AND attention_check_passed = 1)
                    AS attention_checks_passed,
                (SELECT COUNT(*) FROM assignments WHERE submitted_at IS NULL)
                    AS pending_assignments
            """
        ).fetchone()
        stats_dict = dict(stats)
        completed_checks = int(stats_dict.get("attention_checks_completed") or 0)
        passed_checks = int(stats_dict.get("attention_checks_passed") or 0)
        stats_dict["attention_check_pass_rate"] = (
            round(passed_checks / completed_checks * 100, 1)
            if completed_checks
            else None
        )

        transition_rows = conn.execute(
            """
            SELECT
                p.transition,
                COUNT(DISTINCT p.pair_id) AS pair_count,
                COUNT(a.assignment_id) AS assignments,
                SUM(CASE WHEN a.comparison_submitted_at IS NOT NULL THEN 1 ELSE 0 END) AS comparisons,
                SUM(CASE WHEN a.submitted_at IS NOT NULL THEN 1 ELSE 0 END) AS ratings
            FROM pairs p
            LEFT JOIN assignments a
              ON a.pair_id = p.pair_id
             AND a.is_attention_check = 0
            WHERE p.transition IN ('1-2', '2-3')
            GROUP BY p.transition
            ORDER BY p.transition
            """
        ).fetchall()
        return {
            "settings": config,
            "stats": stats_dict,
            "transitions": [dict(row) for row in transition_rows],
            "dataset_sha256": get_meta(conn, "dataset_sha256") or "",
        }


def update_study_settings(
    comparisons_per_participant: int,
    attention_checks_per_participant: int,
    active_transitions: list[str],
    study_open: bool,
) -> dict[str, Any]:
    if comparisons_per_participant < 0:
        raise ValueError("Comparison count cannot be negative.")
    if not 0 <= attention_checks_per_participant <= MAX_ATTENTION_CHECKS:
        raise ValueError(
            f"Attention-check count must be between 0 and {MAX_ATTENTION_CHECKS}."
        )
    clean_transitions = [
        transition
        for transition in VALID_TRANSITIONS
        if transition in active_transitions
    ]
    if not clean_transitions:
        raise ValueError("Select at least one transition.")

    with connect() as conn:
        available = conn.execute(
            f"SELECT COUNT(*) AS n FROM pairs WHERE transition IN ({','.join('?' for _ in clean_transitions)})",
            clean_transitions,
        ).fetchone()["n"]
        if comparisons_per_participant > available:
            raise ValueError(
                f"At most {available} pairs are available for the selected transitions."
            )
        conn.execute("BEGIN IMMEDIATE")
        set_setting(
            conn,
            "comparisons_per_participant",
            str(comparisons_per_participant),
        )
        set_setting(
            conn,
            "attention_checks_per_participant",
            str(attention_checks_per_participant),
        )
        set_setting(conn, "active_transitions", ",".join(clean_transitions))
        set_setting(conn, "study_open", "1" if study_open else "0")
        conn.commit()
        return get_all_settings(conn)

