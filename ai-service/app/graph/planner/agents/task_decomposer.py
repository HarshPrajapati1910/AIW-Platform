import json
from langchain_core.messages import HumanMessage, SystemMessage
from app.core.llm_factory import get_chat_model
from app.domain.planner_models import DecomposedTasksOutput
from app.graph.planner.planner_state import PlannerGraphState

SYSTEM_PROMPT = """You are an Enterprise Engineering & QA Tech Lead.
Decompose each user story into actionable engineering tasks ('Developer') and verification tasks ('Tester').
Rules:
1. Assign sequential task codes starting at AIW-101.
2. Every story MUST have at least one 'Developer' implementation task and one 'Tester' QA verification task.
3. Provide concrete, testable acceptance_criteria strings for every task.
4. Tag each task with relevant technical skill_tags (e.g., ['C#', '.NET', 'Angular', 'Python', 'QA', 'Playwright'])."""


def decompose_tasks_node(state: PlannerGraphState) -> dict:
    llm = get_chat_model(task_type="planner", byok_config=state.get("byok_config"), json_mode=False)
    structured_llm = llm.with_structured_output(DecomposedTasksOutput)

    stories_json = json.dumps([s.model_dump() for s in state["stories"]], indent=2)
    result: DecomposedTasksOutput = structured_llm.invoke([
        SystemMessage(content=SYSTEM_PROMPT),
        HumanMessage(content=f"User Stories:\n{stories_json}"),
    ])
    return {"tasks": result.tasks}