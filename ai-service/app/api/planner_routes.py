import asyncio
import logging
import time
from fastapi import APIRouter, Header, HTTPException
from app.config import settings
from app.domain.planner_models import PlanRequest, PlanResponse
from app.graph.planner.planner_workflow import planner_graph
from pathlib import Path
from pydantic import BaseModel
from app.services.git_fetcher import ephemeral_repo_clone
from app.graph.workflow import review_graph

router = APIRouter(prefix="/v1", tags=["Workspace Planner"])
logger = logging.getLogger("ai_service.planner")

# Serialize heavy local Ollama invocations so VRAM/RAM never spikes under concurrent jobs
_llm_semaphore = asyncio.Semaphore(1)

class GitAuditRequest(BaseModel):
    workspace_id: str
    work_task_id: str | None = None
    task_title: str | None = None
    acceptance_criteria: list[str] = []
    repo_url: str
    branch: str = "main"
    commit_sha: str
    pull_request_number: int | None = None
    git_token: str | None = None

@router.post("/documents/plan", response_model=PlanResponse)
async def generate_workspace_plan(
    payload: PlanRequest,
    x_internal_key: str | None = Header(default=None),
):
    started = time.perf_counter()
    logger.info(
        "Workspace plan request started",
        extra={
            "operation": "documents.plan",
            "input_counts": {
                "team_roster": len(payload.team_roster),
                "document_characters": len(payload.document_text),
            },
        },
    )
    if x_internal_key != settings.INTERNAL_API_KEY:
        raise HTTPException(status_code=401, detail="Invalid or missing internal service key.")

    async with _llm_semaphore:
        try:
            final_state = await asyncio.to_thread(
                planner_graph.invoke,
                {
                    "document_title": payload.document_title,
                    "document_text": payload.document_text,
                    "team_roster": payload.team_roster,
                    "byok_config": payload.byok_config,
                    "stories": [],
                    "tasks": [],
                },
            )
        except Exception as ex:
            logger.exception("Workspace planner graph execution failed")
            raise HTTPException(status_code=500, detail=f"Planner graph execution failed: {ex}") from ex

    result = PlanResponse(
        workspace_id=payload.workspace_id,
        project_document_id=payload.project_document_id,
        stories=final_state["stories"],
        tasks=final_state["tasks"],
    )
    logger.info(
        "Workspace plan request completed",
        extra={
            "operation": "documents.plan",
            "duration_ms": round((time.perf_counter() - started) * 1000, 2),
            "output_counts": {
                "stories": len(result.stories),
                "tasks": len(result.tasks),
                "assigned_members": sum(1 for task in result.tasks if task.assigned_member_id),
            },
        },
    )
    return result

@router.post("/audit/git-pr")
async def audit_git_pull_request(
    payload: GitAuditRequest,
    x_internal_key: str | None = Header(default=None),
):
    started = time.perf_counter()
    logger.info(
        "Git pull request audit started",
        extra={"operation": "audit.git-pr", "input_counts": {"acceptance_criteria": len(payload.acceptance_criteria)}},
    )
    if x_internal_key != settings.INTERNAL_API_KEY:
        raise HTTPException(status_code=401, detail="Invalid or missing internal service key.")

    ALLOWED_EXTS = {".cs", ".py", ".ts", ".html", ".sql", ".js"}

    async with _llm_semaphore:
        async def _run_ephemeral_audit() -> dict:
            with ephemeral_repo_clone(payload.repo_url, payload.branch, payload.git_token) as repo_dir:
                collected_files: list[str] = []
                total_chars = 0

                for file_path in Path(repo_dir).rglob("*"):
                    if not file_path.is_file() or ".git" in file_path.parts:
                        continue
                    if file_path.suffix.lower() not in ALLOWED_EXTS:
                        continue

                    rel_path = file_path.relative_to(repo_dir).as_posix()
                    content = file_path.read_text(encoding="utf-8", errors="ignore")
                    snippet = f"--- FILE: {rel_path} ---\n{content[:4000]}\n"

                    if total_chars + len(snippet) > 24000:
                        break
                    collected_files.append(snippet)
                    total_chars += len(snippet)

                combined_code = "\n".join(collected_files) or "// No matching source files found."
                criteria_block = (
                    "\n".join(f"- {c}" for c in payload.acceptance_criteria)
                    if payload.acceptance_criteria
                    else "General engineering best practices (Security, Performance, Architecture)."
                )

                review_input = (
                    f"Pull Request #{payload.pull_request_number or 'N/A'} | Commit: {payload.commit_sha}\n"
                    f"Linked Task: {payload.task_title or 'Unlinked'}\n"
                    f"Acceptance Criteria:\n{criteria_block}\n\n"
                    f"Repository Snapshot:\n{combined_code}"
                )

                result = await review_graph.ainvoke({
                    "source_code": review_input,
                    "filename": f"PR-{payload.pull_request_number or payload.commit_sha[:7]}",
                })
                return result

        try:
            audit_result = await _run_ephemeral_audit()
            logger.info(
                "Git pull request audit completed",
                extra={
                    "operation": "audit.git-pr",
                    "duration_ms": round((time.perf_counter() - started) * 1000, 2),
                },
            )
            return {
                "workspace_id": payload.workspace_id,
                "work_task_id": payload.work_task_id,
                "commit_sha": payload.commit_sha,
                "pull_request_number": payload.pull_request_number,
                "audit_result": audit_result,
            }
        except Exception as ex:
            logger.exception("Ephemeral Git audit failed")
            raise HTTPException(status_code=500, detail=f"Ephemeral Git audit failed: {ex}") from ex
    logger.info(
        "Git pull request audit completed",
        extra={
            "operation": "audit.git-pr",
            "duration_ms": round((time.perf_counter() - started) * 1000, 2),
        },
    )