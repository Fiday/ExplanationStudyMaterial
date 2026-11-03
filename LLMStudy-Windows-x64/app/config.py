from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path

from dotenv import load_dotenv


BASE_DIR = Path(__file__).resolve().parent.parent
load_dotenv(BASE_DIR / "state" / "study.env", encoding="utf-8-sig", interpolate=False)


def env_bool(name: str, default: bool) -> bool:
    raw = os.getenv(name)
    if raw is None:
        return default
    return raw.strip().lower() in {"1", "true", "yes", "on"}


def env_int(name: str, default: int) -> int:
    raw = os.getenv(name)
    if raw is None or not raw.strip():
        return default
    return int(raw)


def env_path(name: str, default: Path) -> Path:
    raw = os.getenv(name)
    path = Path(raw).expanduser() if raw else default
    return (BASE_DIR / path).resolve()


def env_csv(name: str, default: str) -> tuple[str, ...]:
    raw = os.getenv(name, default)
    return tuple(item.strip() for item in raw.split(",") if item.strip())


@dataclass(frozen=True)
class Settings:
    app_name: str
    study_title: str
    study_id: str
    consent_version: str
    secret_key: str
    database_path: Path
    explanations_csv: Path
    feedback_csv: Path | None
    audio_directory: Path | None
    comparisons_default: int
    attention_checks_default: int
    active_transitions_default: tuple[str, ...]
    study_open_default: bool
    cookie_name: str
    cookie_max_age_seconds: int
    trusted_hosts: tuple[str, ...]
    admin_username: str
    admin_password: str


def load_settings() -> Settings:
    feedback_default = BASE_DIR / "data" / "feedback_transition_rows.csv"
    feedback_path = env_path("FEEDBACK_CSV", feedback_default)
    if os.getenv("FEEDBACK_CSV", "").strip() and not feedback_path.is_file():
        raise RuntimeError(f"Feedback CSV not found: {feedback_path}")
    audio_directory = env_path("AUDIO_DIRECTORY", BASE_DIR / "audio")

    secret_key = os.getenv("SECRET_KEY", "")
    admin_password = os.getenv("ADMIN_PASSWORD", "")
    if secret_key in {"", "{SIGNING_KEY}", "development-only-change-this-secret"} or admin_password in {
        "", "{ADMIN_PASSWORD}", "change-this-admin-password"
    }:
        raise RuntimeError("Run Start-Study.cmd init to create state/study.env, then set both credentials.")
    return Settings(
        app_name=os.getenv("APP_NAME", "LLM Pairwise Rating Study"),
        study_title=os.getenv(
            "STUDY_TITLE",
            "Compare two driving explanations",
        ),
        study_id=os.getenv("STUDY_ID", "llm_feedback_pairwise_web_v1_2_clean"),
        consent_version=os.getenv("CONSENT_VERSION", "1.0"),
        secret_key=secret_key,
        database_path=env_path(
            "DATABASE_PATH",
            BASE_DIR / "state" / "ratings.sqlite3",
        ),
        explanations_csv=env_path(
            "EXPLANATIONS_CSV",
            BASE_DIR / "data" / "CombinedExplanations.csv",
        ),
        feedback_csv=feedback_path if feedback_path.is_file() else None,
        audio_directory=audio_directory,
        comparisons_default=env_int("COMPARISONS_PER_PARTICIPANT", 20),
        attention_checks_default=env_int("ATTENTION_CHECKS_PER_PARTICIPANT", 2),
        active_transitions_default=env_csv(
            "ACTIVE_TRANSITIONS",
            "1-2,2-3",
        ),
        study_open_default=env_bool("STUDY_OPEN", True),
        cookie_name=os.getenv("COOKIE_NAME", "llm_study_rater_v14"),
        cookie_max_age_seconds=env_int(
            "COOKIE_MAX_AGE_SECONDS",
            60 * 60 * 24 * 365,
        ),
        trusted_hosts=env_csv(
            "TRUSTED_HOSTS",
            "study.tallgin.com,localhost,127.0.0.1",
        ),
        admin_username=os.getenv("ADMIN_USERNAME", "studyadmin"),
        admin_password=admin_password,
    )


settings = load_settings()
