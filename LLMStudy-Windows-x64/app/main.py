from __future__ import annotations

import csv
import hmac
import io
import json
import logging
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Annotated, Any

from fastapi import Depends, FastAPI, HTTPException, Request, Response, status
from fastapi.responses import FileResponse, HTMLResponse, JSONResponse, PlainTextResponse, RedirectResponse, StreamingResponse
from fastapi.security import HTTPBasic, HTTPBasicCredentials
from fastapi.staticfiles import StaticFiles
from fastapi.templating import Jinja2Templates
from pydantic import BaseModel, Field
from starlette.middleware.trustedhost import TrustedHostMiddleware

from .config import BASE_DIR, settings
from .database import (
    APP_VERSION,
    EXPORT_FIELDS,
    all_comparisons_complete,
    admin_dashboard_data,
    create_participant_and_assignments,
    get_current_trial,
    get_later_audio_reference,
    get_participant,
    get_participant_by_resume_code,
    get_progress,
    get_public_study_status,
    initialize_database,
    iter_export_rows,
    submit_comparison_rating,
    submit_plausibility_rating,
    update_study_settings,
)
from .security import require_same_origin, sign_participant_id, verify_participant_cookie


logger = logging.getLogger("llm-study")
security = HTTPBasic(auto_error=False)
templates = Jinja2Templates(directory=str(BASE_DIR / "app" / "templates"))
templates.env.globals["asset_version"] = APP_VERSION


class StartRequest(BaseModel):
    consent: bool


class ResumeRequest(BaseModel):
    resume_code: str = Field(min_length=4, max_length=64)


class RatingRequest(BaseModel):
    detail: int = Field(ge=-3, le=3)
    empathy: int = Field(ge=-3, le=3)
    elapsed_seconds: float = Field(ge=0, le=86400)


class PlausibilityRequest(BaseModel):
    plausibility: int = Field(ge=1, le=7)
    elapsed_seconds: float = Field(ge=0, le=86400)


class AdminSettingsRequest(BaseModel):
    comparisons_per_participant: int = Field(ge=0)
    attention_checks_per_participant: int = Field(ge=0, le=20)
    active_transitions: list[str]
    study_open: bool


@asynccontextmanager
async def lifespan(_app: FastAPI):
    info = initialize_database()
    logger.info(
        "Initialized dataset %s with %s pairs",
        info["dataset_sha256"][:12],
        info["pair_count"],
    )
    if info["import_issues"]:
        logger.warning("Pair import issues: %s", info["import_issues"])
    yield


app = FastAPI(
    title=settings.app_name,
    version=APP_VERSION,
    openapi_url=None,
    docs_url=None,
    redoc_url=None,
    lifespan=lifespan,
)
app.add_middleware(
    TrustedHostMiddleware,
    allowed_hosts=list(settings.trusted_hosts),
)
app.mount(
    "/static",
    StaticFiles(directory=str(BASE_DIR / "app" / "static")),
    name="static",
)


@app.middleware("http")
async def security_headers(request: Request, call_next):
    response = await call_next(request)
    response.headers["X-Content-Type-Options"] = "nosniff"
    response.headers["X-Frame-Options"] = "DENY"
    response.headers["Referrer-Policy"] = "no-referrer"
    response.headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()"
    response.headers[
        "Content-Security-Policy"
    ] = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; media-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'"
    if request.url.path.startswith("/static/"):
        response.headers["Cache-Control"] = "public, max-age=3600"
    else:
        response.headers["Cache-Control"] = "no-store"
    return response


def admin_required(
    credentials: Annotated[HTTPBasicCredentials | None, Depends(security)],
) -> str:
    valid_user = credentials is not None and hmac.compare_digest(
        credentials.username.encode("utf-8"),
        settings.admin_username.encode("utf-8"),
    )
    valid_password = credentials is not None and hmac.compare_digest(
        credentials.password.encode("utf-8"),
        settings.admin_password.encode("utf-8"),
    )
    if not (valid_user and valid_password):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Invalid administrator credentials.",
            headers={"WWW-Authenticate": "Basic"},
        )
    return credentials.username


def participant_from_request(request: Request) -> Any | None:
    participant_id = verify_participant_cookie(
        request.cookies.get(settings.cookie_name)
    )
    if not participant_id:
        return None
    return get_participant(participant_id)


def require_participant(request: Request):
    participant = participant_from_request(request)
    if participant is None:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="No active study session.",
        )
    return participant


def set_participant_cookie(request: Request, response: Response, participant_id: str) -> None:
    local_http = (
        request.url.scheme == "http"
        and request.url.hostname in {"127.0.0.1", "localhost", "::1"}
    )
    response.set_cookie(
        key=settings.cookie_name,
        value=sign_participant_id(participant_id),
        max_age=settings.cookie_max_age_seconds,
        httponly=True,
        secure=not local_http,
        samesite="lax",
        path="/",
    )


def resolve_audio_file(
    reference: str,
    source_participant_id: str,
    session: int,
) -> Path | None:
    root = settings.audio_directory
    if root is None or not root.exists() or not reference:
        return None

    normalized = reference.replace("\\", "/").lstrip("/")
    filename = Path(normalized).name
    candidates = [
        root / normalized,
        root
        / "explanation_responses"
        / source_participant_id
        / f"session{session}_scenario{session - 1}"
        / filename,
        root
        / source_participant_id
        / f"session{session}_scenario{session - 1}"
        / filename,
        root / source_participant_id / f"session{session}" / filename,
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


@app.get("/", response_class=HTMLResponse)
def home(request: Request):
    participant = participant_from_request(request)
    public_status = get_public_study_status()
    progress = get_progress(participant["participant_id"]) if participant else None
    return templates.TemplateResponse(
        request=request,
        name="home.html",
        context={
            "study_title": settings.study_title,
            "study_open": public_status["study_open"],
            "comparison_count": public_status["comparisons_for_new_participant"],
            "attention_check_count": public_status["attention_checks_for_new_participant"],
            "part1_item_count": public_status["part1_items_for_new_participant"],
            "participant": participant,
            "progress": progress,
        },
    )


@app.get("/study", response_class=HTMLResponse)
def study_page(request: Request):
    participant = participant_from_request(request)
    if participant is None:
        return RedirectResponse("/", status_code=status.HTTP_303_SEE_OTHER)
    progress = get_progress(participant["participant_id"])
    if progress["total"] and progress["completed"] >= progress["total"]:
        return RedirectResponse("/complete", status_code=status.HTTP_303_SEE_OTHER)
    return templates.TemplateResponse(
        request=request,
        name="study.html",
        context={
            "study_title": settings.study_title,
            "resume_code": participant["resume_code"],
        },
    )


@app.get("/complete", response_class=HTMLResponse)
def complete_page(request: Request):
    participant = participant_from_request(request)
    if participant is None:
        return RedirectResponse("/", status_code=status.HTTP_303_SEE_OTHER)
    progress = get_progress(participant["participant_id"])
    if progress["completed"] < progress["total"]:
        return RedirectResponse("/study", status_code=status.HTTP_303_SEE_OTHER)
    return templates.TemplateResponse(
        request=request,
        name="complete.html",
        context={
            "study_title": settings.study_title,
            "resume_code": participant["resume_code"],
            "comparison_count": progress["completed"],
            "attention_check_count": progress["attention_total"],
        },
    )


@app.post("/api/start")
def start_study(payload: StartRequest, request: Request):
    require_same_origin(request)
    if not payload.consent:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Consent is required to participate.",
        )

    existing = participant_from_request(request)
    if existing:
        response = JSONResponse({"next": "/study", "resumed": True})
        set_participant_cookie(request, response, existing["participant_id"])
        return response

    try:
        participant = create_participant_and_assignments()
    except PermissionError as exc:
        raise HTTPException(
            status_code=status.HTTP_403_FORBIDDEN,
            detail=str(exc),
        ) from exc

    response = JSONResponse(
        {
            "next": "/study",
            "resumed": False,
            "resume_code": participant["resume_code"],
        }
    )
    set_participant_cookie(request, response, participant["participant_id"])
    return response


@app.post("/api/resume")
def resume_study(payload: ResumeRequest, request: Request):
    require_same_origin(request)
    participant = get_participant_by_resume_code(payload.resume_code)
    if participant is None:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail="Resume code not found.",
        )
    progress = get_progress(participant["participant_id"])
    destination = "/complete" if progress["completed"] >= progress["total"] else "/study"
    response = JSONResponse({"next": destination})
    set_participant_cookie(request, response, participant["participant_id"])
    return response


@app.post("/api/forget")
def forget_browser(request: Request):
    require_same_origin(request)
    response = JSONResponse({"next": "/"})
    response.delete_cookie(settings.cookie_name, path="/")
    return response


@app.get("/api/trial/current")
def current_trial(request: Request):
    participant = require_participant(request)
    row = get_current_trial(participant["participant_id"])
    progress = get_progress(participant["participant_id"])
    if row is None:
        return {"complete": True, "next": "/complete"}

    left_is_later = bool(row["left_is_later"])
    if left_is_later:
        left_prefix, right_prefix = "later", "earlier"
    else:
        left_prefix, right_prefix = "earlier", "later"

    is_comparison_phase = not bool(row["comparison_submitted_at"])
    common = {
        "complete": False,
        "trial_id": row["assignment_id"],
        "trial_number": row["trial_number"],
        "total_trials": (
            progress["comparison_total"]
            if is_comparison_phase
            else progress["regular_total"]
        ),
        "regular_trials": progress["regular_total"],
        "attention_trials": progress["attention_total"],
        "completed_trials": progress["completed"],
        "comparisons_completed": progress["comparisons_completed"],
        "regular_comparisons_completed": progress[
            "regular_comparisons_completed"
        ],
        "attention_checks_completed": progress["attention_checks_completed"],
        "plausibility_completed": progress["plausibility_completed"],
        "study_phase": progress["phase"],
        "resume_code": participant["resume_code"],
        "scenario": {
            "criticality": row["event_criticality_label"],
            "density": row["traffic_density_label"],
            "road_type": row["road_type_label"],
        },
    }

    if not row["comparison_submitted_at"]:
        return {
            **common,
            "phase": "comparison",
            "is_attention_check": bool(row["is_attention_check"]),
            "attention_instruction": (
                row["attention_instruction"]
                if bool(row["is_attention_check"])
                else None
            ),
            "a": {
                "incident_description": row[
                    f"{left_prefix}_incident_description"
                ],
                "explanation": row[f"{left_prefix}_explanation"],
            },
            "b": {
                "incident_description": row[
                    f"{right_prefix}_incident_description"
                ],
                "explanation": row[f"{right_prefix}_explanation"],
            },
        }

    reviewed_side = "A" if left_is_later else "B"
    audio_file = None
    if row["later_type_audio"]:
        audio_file = resolve_audio_file(
            reference=row["later_response_audio_path"],
            source_participant_id=row["source_participant_id"],
            session=int(row["to_session"]),
        )

    reasoning = (row["later_reasoning"] or "").strip()
    try:
        matching_history = json.loads(
            row["later_matching_history_json"] or "[]"
        )
    except (TypeError, json.JSONDecodeError):
        matching_history = []
    return {
        **common,
        "phase": "reasoning",
        "review": {
            "response_label": reviewed_side,
            "incident": {
                "type": row["later_incident_type"] or "Not specified",
                "description": row["later_incident_description"],
                "technical_details": (
                    row["later_technical_details"]
                    or "No additional technical details were supplied."
                ),
            },
            "matching_previous_feedback": matching_history,
            "output": {
                "delivery_type": (
                    "Audio" if row["later_type_audio"] else "Text"
                ),
                "transcript": row["later_explanation"],
                "speaking_instruction": (
                    row["later_instruction"] or "No instruction recorded."
                ),
                "audio_available": audio_file is not None,
                "audio_url": (
                    f"/api/trial/{row['assignment_id']}/audio"
                    if audio_file is not None
                    else None
                ),
            },
            "reasoning": (
                reasoning
                if reasoning and reasoning.upper() != "NA"
                else "No LLM reasoning was recorded for this output."
            ),
        },
    }


@app.post("/api/trial/{assignment_id}/compare")
def compare_trial(
    assignment_id: str,
    payload: RatingRequest,
    request: Request,
):
    require_same_origin(request)
    participant = require_participant(request)
    try:
        result = submit_comparison_rating(
            participant_id=participant["participant_id"],
            assignment_id=assignment_id,
            detail_raw=payload.detail,
            empathy_raw=payload.empathy,
            elapsed_seconds=payload.elapsed_seconds,
        )
    except ValueError as exc:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=str(exc),
        ) from exc
    except LookupError as exc:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail=str(exc),
        ) from exc

    return {**result, "complete": False, "next": "/study"}


# Backward-compatible endpoint for a browser that still has version 1.0 JS
# cached. It now saves only the blinded comparison and moves to phase two.
@app.post("/api/trial/{assignment_id}/rate")
def rate_trial_compatibility(
    assignment_id: str,
    payload: RatingRequest,
    request: Request,
):
    return compare_trial(assignment_id, payload, request)


@app.post("/api/trial/{assignment_id}/plausibility")
def plausibility_trial(
    assignment_id: str,
    payload: PlausibilityRequest,
    request: Request,
):
    require_same_origin(request)
    participant = require_participant(request)
    try:
        result = submit_plausibility_rating(
            participant_id=participant["participant_id"],
            assignment_id=assignment_id,
            plausibility_later=payload.plausibility,
            elapsed_seconds=payload.elapsed_seconds,
        )
    except ValueError as exc:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=str(exc),
        ) from exc
    except LookupError as exc:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail=str(exc),
        ) from exc

    return {
        **result,
        "complete": result.get("remaining") == 0,
        "next": "/complete" if result.get("remaining") == 0 else "/study",
    }


@app.get("/api/trial/{assignment_id}/audio")
def trial_audio(assignment_id: str, request: Request):
    participant = require_participant(request)
    if not all_comparisons_complete(participant["participant_id"]):
        raise HTTPException(
            status_code=status.HTTP_403_FORBIDDEN,
            detail="Complete all blinded comparisons before reviewing audio.",
        )
    row = get_later_audio_reference(
        participant_id=participant["participant_id"],
        assignment_id=assignment_id,
    )
    if row is None:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail="Audio trial not found.",
        )
    if not row["comparison_submitted_at"]:
        raise HTTPException(
            status_code=status.HTTP_403_FORBIDDEN,
            detail="Complete the blinded comparison before reviewing audio.",
        )
    if not row["later_type_audio"]:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail="This output was delivered as text, not audio.",
        )

    audio_file = resolve_audio_file(
        reference=row["later_response_audio_path"],
        source_participant_id=row["source_participant_id"],
        session=int(row["to_session"]),
    )
    if audio_file is None:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail="The configured audio file is not available.",
        )
    return FileResponse(
        path=audio_file,
        filename=audio_file.name,
        media_type="audio/mpeg",
    )


@app.get("/admin", response_class=HTMLResponse)
def admin_page(request: Request, _admin: str = Depends(admin_required)):
    dashboard = admin_dashboard_data()
    return templates.TemplateResponse(
        request=request,
        name="admin.html",
        context={
            "study_title": settings.study_title,
            "dashboard": dashboard,
        },
    )


@app.post("/admin/api/settings")
def admin_settings(
    payload: AdminSettingsRequest,
    request: Request,
    _admin: str = Depends(admin_required),
):
    require_same_origin(request)
    try:
        updated = update_study_settings(
            comparisons_per_participant=payload.comparisons_per_participant,
            attention_checks_per_participant=payload.attention_checks_per_participant,
            active_transitions=payload.active_transitions,
            study_open=payload.study_open,
        )
    except ValueError as exc:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=str(exc),
        ) from exc
    return {"settings": updated}


@app.get("/admin/export.csv")
def export_ratings(_admin: str = Depends(admin_required)):
    def stream():
        buffer = io.StringIO()
        writer = csv.DictWriter(buffer, fieldnames=EXPORT_FIELDS)
        writer.writeheader()
        yield buffer.getvalue()
        buffer.seek(0)
        buffer.truncate(0)
        for row in iter_export_rows():
            writer.writerow(row)
            yield buffer.getvalue()
            buffer.seek(0)
            buffer.truncate(0)

    headers = {
        "Content-Disposition": "attachment; filename=llm_pairwise_human_ratings.csv"
    }
    return StreamingResponse(
        stream(),
        media_type="text/csv; charset=utf-8",
        headers=headers,
    )


@app.get("/healthz")
def healthz():
    status_data = get_public_study_status()
    return {
        "status": "ok",
        "app_version": APP_VERSION,
        "pairs": status_data["available_pair_count"],
    }


@app.get("/robots.txt", response_class=PlainTextResponse)
def robots():
    return "User-agent: *\nDisallow: /\n"
