"""Entry point for the Windows study distribution."""
from __future__ import annotations

import argparse
import logging
import os
import secrets
import sqlite3
import sys
import tempfile
from contextlib import closing
from demo_data import ensure_demo
from datetime import datetime, timezone
from logging.handlers import RotatingFileHandler
from pathlib import Path

BASE = Path(__file__).resolve().parent
STATE = BASE / "state"
CONFIG = STATE / "study.env"


def publish_new(source: Path, destination: Path) -> None:
    """Atomically publish a complete file, refusing to replace an existing one."""
    if os.name == "nt":
        source.rename(destination)  # On Windows this fails if destination exists.
    else:
        os.link(source, destination)


def configure() -> None:
    # On Windows, Python 3.13 applies a private ACL when creating mode 0o700.
    STATE.mkdir(mode=0o700, exist_ok=True)
    if CONFIG.exists():
        return
    ensure_demo(STATE / "synthetic-inputs")
    contents = (BASE / "settings.template").read_text(encoding="utf-8")
    contents = contents.replace("{SIGNING_KEY}", secrets.token_hex(32))
    contents = contents.replace("{ADMIN_PASSWORD}", secrets.token_urlsafe(24))
    contents = contents.replace("{COOKIE_SUFFIX}", secrets.token_hex(8))
    with tempfile.NamedTemporaryFile(dir=STATE, delete=False) as tmp:
        temporary = Path(tmp.name)
    try:
        temporary.write_text(contents, encoding="utf-8")
        try:
            publish_new(temporary, CONFIG)
        except FileExistsError:
            pass  # A concurrent first launch created the configuration.
    finally:
        temporary.unlink(missing_ok=True)


def copy_database(source: Path, destination: Path) -> None:
    from app.config import settings
    from app.database import file_hash

    if not source.is_file():
        raise ValueError(f"Database does not exist: {source}")
    if any(Path(str(destination) + suffix).exists() for suffix in ("", "-wal", "-shm", "-journal")):
        raise FileExistsError(f"Destination already exists: {destination}. Use a new, separate installation to restore.")
    destination.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=destination.parent, suffix=".tmp", delete=False) as tmp:
        temporary = Path(tmp.name)
    try:
        uri = source.resolve().as_uri() + "?mode=ro"
        with closing(sqlite3.connect(uri, uri=True)) as original, closing(sqlite3.connect(temporary)) as copy:
            original.backup(copy)
            copy.execute("PRAGMA journal_mode=DELETE")
            if copy.execute("PRAGMA quick_check").fetchall() != [("ok",)]:
                raise ValueError("SQLite integrity check failed.")
            tables = {row[0] for row in copy.execute("SELECT name FROM sqlite_master WHERE type='table'")}
            if not {"meta", "study_settings", "participants", "assignments", "pairs"} <= tables:
                raise ValueError("The source is not a study database.")
            stored = copy.execute("SELECT value FROM meta WHERE key='dataset_sha256'").fetchone()
            if stored != (file_hash([settings.explanations_csv, settings.feedback_csv]),):
                raise ValueError("The database and the two configured study CSVs have different dataset fingerprints.")
        publish_new(temporary, destination)
    finally:
        temporary.unlink(missing_ok=True)


def main() -> int:
    parser = argparse.ArgumentParser(description="Windows pairwise explanation study")
    commands = parser.add_subparsers(dest="command")
    serve = commands.add_parser("serve", help="run the local web server (default)")
    serve.add_argument("--scheduled", action="store_true", help="write server messages to state/server.log")
    commands.add_parser("init", help="create configuration and credentials without starting a cohort")
    commands.add_parser("port", help="print the configured loopback port")
    commands.add_parser("backup", help="create a consistent, timestamped database backup")
    restore = commands.add_parser("restore", help="copy a study database into a new installation")
    restore.add_argument("source", type=Path)
    args = parser.parse_args()
    configure()

    if getattr(args, "scheduled", False):
        handler = RotatingFileHandler(STATE / "server.log", maxBytes=2_000_000, backupCount=3, encoding="utf-8")
    else:
        handler = logging.StreamHandler()
    logging.basicConfig(level=logging.INFO, handlers=[handler], format="%(asctime)s %(levelname)s %(name)s %(message)s")

    from app.config import settings, env_int

    port = env_int("STUDY_PORT", 8000)
    if not 1 <= port <= 65535:
        raise ValueError("STUDY_PORT must be between 1 and 65535.")
    if args.command == "init":
        print(f"Study configuration and administrator credentials: {CONFIG}")
    elif args.command == "port":
        print(port)
    elif args.command == "restore":
        copy_database(args.source, settings.database_path)
        print(f"Restored database to {settings.database_path}. Review enrollment settings in /admin.")
    elif args.command == "backup":
        stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
        destination = STATE / "backups" / f"ratings-{stamp}.sqlite3"
        copy_database(settings.database_path, destination)
        print(f"Backup saved to {destination}")
    else:
        import uvicorn

        logging.info("Starting the study on http://127.0.0.1:%s/  |  Admin credentials: %s", port, CONFIG)
        server = uvicorn.Server(uvicorn.Config(
            "app.main:app", host="127.0.0.1", port=port, workers=1,
            loop="asyncio", http="h11", ws="none", access_log=False,
            log_config=None, server_header=False, proxy_headers=True, forwarded_allow_ips="127.0.0.1",
        ))
        server.run()
        if not server.started:
            return 1
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, RuntimeError, sqlite3.Error) as exc:
        logging.error("%s", exc)
        sys.exit(1)
