from __future__ import annotations

import argparse
import csv
from pathlib import Path


def normalize_session(value: str) -> int:
    return int(float(value))


def find_audio(root: Path, reference: str, participant: str, session: int) -> Path | None:
    if not reference:
        return None
    normalized = reference.replace("\\", "/").lstrip("/")
    filename = Path(normalized).name
    candidates = [
        root / normalized,
        root / "explanation_responses" / participant / f"session{session}_scenario{session - 1}" / filename,
        root / participant / f"session{session}_scenario{session - 1}" / filename,
        root / participant / f"session{session}" / filename,
        root / filename,
    ]
    resolved_root = root.resolve()
    for candidate in candidates:
        try:
            resolved = candidate.resolve()
            resolved.relative_to(resolved_root)
        except (OSError, ValueError):
            continue
        if resolved.is_file():
            return resolved
    return None


def main() -> int:
    parser = argparse.ArgumentParser(description="Audit MP3 availability for the web study.")
    parser.add_argument("audio_directory", type=Path)
    parser.add_argument(
        "--csv",
        type=Path,
        default=Path("data/CombinedExplanations.csv"),
    )
    args = parser.parse_args()

    root = args.audio_directory.resolve()
    found = 0
    missing: list[str] = []
    with args.csv.open("r", newline="", encoding="utf-8-sig") as handle:
        for row in csv.DictReader(handle):
            if str(row.get("type", "")).strip().lower() not in {"true", "1", "yes", "audio"}:
                continue
            participant = row["participantId"].strip()
            session = normalize_session(row["sessionIndex"])
            incident = row["incidentId"].strip()
            reference = (row.get("responseAudioPath") or "").strip()
            path = find_audio(root, reference, participant, session)
            if path:
                found += 1
            else:
                missing.append(
                    f"{participant} session {session} incident {incident}: {reference or '(empty reference)'}"
                )

    print(f"Audio files found: {found}")
    print(f"Audio files missing: {len(missing)}")
    for item in missing[:100]:
        print(f"  - {item}")
    if len(missing) > 100:
        print(f"  ... and {len(missing) - 100} more")
    return 1 if missing else 0


if __name__ == "__main__":
    raise SystemExit(main())
