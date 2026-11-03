from __future__ import annotations

import base64
import hashlib
import hmac
import secrets
from urllib.parse import urlparse

from fastapi import HTTPException, Request, status

from .config import settings


def sign_participant_id(participant_id: str) -> str:
    signature = hmac.new(
        settings.secret_key.encode("utf-8"),
        participant_id.encode("utf-8"),
        hashlib.sha256,
    ).digest()
    encoded = base64.urlsafe_b64encode(signature).decode("ascii").rstrip("=")
    return f"{participant_id}.{encoded}"


def verify_participant_cookie(token: str | None) -> str | None:
    if not token or "." not in token:
        return None
    participant_id, supplied = token.rsplit(".", 1)
    if not supplied.isascii():
        return None
    expected = sign_participant_id(participant_id).rsplit(".", 1)[1]
    if not hmac.compare_digest(supplied, expected):
        return None
    return participant_id


def generate_resume_code() -> str:
    # 12 characters, avoiding ambiguous characters.
    alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
    return "".join(secrets.choice(alphabet) for _ in range(12))


def require_same_origin(request: Request) -> None:
    """Reject cross-origin state-changing browser requests."""
    origin = request.headers.get("origin")
    if not origin:
        return

    parsed = urlparse(origin)
    request_host = request.headers.get("host", "")
    if parsed.netloc.lower() != request_host.lower():
        raise HTTPException(
            status_code=status.HTTP_403_FORBIDDEN,
            detail="Cross-origin request rejected.",
        )
