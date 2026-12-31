import json
from langchain_core.messages import HumanMessage, SystemMessage
from app.core.llm_factory import get_chat_model
from app.domain.planner_models import DecomposedTasksOutput
from app.graph.planner.planner_state import PlannerGraphState
from app.core.model_logging import invoke_model
from app.graph.planner.role_utils import normalize_task_role

SYSTEM_PROMPT = """You are an Enterprise Engineering & QA Tech Lead.
Decompose each user story into actionable tasks and assign each task exactly one role:
'Developer' for implementation, 'Tester' for QA and verification, 'Architect' for architecture and system design,
or 'ProjectManager' for planning and stakeholder coordination.
Rules:
1. Assign sequential task codes starting at AIW-101.
2. Every story MUST have at least one 'Developer' implementation task and one 'Tester' QA verification task.
3. Provide concrete, testable acceptance_criteria strings for every task.
4. Add only skill_tags directly relevant to that task; do not copy generic tags onto every task.
   For example, testing tasks may use ['Playwright', 'API Testing']; implementation tasks should use their
   actual language or framework, and planning tasks should use relevant planning skills."""


def decompose_tasks_node(state: PlannerGraphState) -> dict:
    llm = get_chat_model(task_type="planner", byok_config=state.get("byok_config"), json_mode=False)
    structured_llm = llm.with_structured_output(DecomposedTasksOutput)

    stories_json = json.dumps([s.model_dump() for s in state["stories"]], indent=2)
    result: DecomposedTasksOutput = invoke_model(structured_llm, [
        SystemMessage(content=SYSTEM_PROMPT),
        HumanMessage(content=f"User Stories:\n{stories_json}"),
    ], "planner.task_decomposer")
    for task in result.tasks:
        task.required_role = normalize_task_role(task.required_role, task.title, task.description)
    return {"tasks": result.tasks}