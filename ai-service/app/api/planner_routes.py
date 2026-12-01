import asyncio
from fastapi import APIRouter, Header, HTTPException
from app.config import settings
from app.domain.planner_models import PlanRequest, PlanResponse
from app.graph.planner.planner_workflow import planner_graph

router = APIRouter(prefix="/v1", tags=["Workspace Planner"])

# Serialize heavy local Ollama invocations so VRAM/RAM never spikes under concurrent jobs
_llm_semaphore = asyncio.Semaphore(1)


@router.post("/documents/plan", response_model=PlanResponse)
async def generate_workspace_plan(
    payload: PlanRequest,
    x_internal_key: str | None = Header(default=None),
):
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
            raise HTTPException(status_code=500, detail=f"Planner graph execution failed: {ex}") from ex

    return PlanResponse(
        workspace_id=payload.workspace_id,
        project_document_id=payload.project_document_id,
        stories=final_state["stories"],
        tasks=final_state["tasks"],
    )