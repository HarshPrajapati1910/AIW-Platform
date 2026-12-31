from langchain_core.messages import HumanMessage, SystemMessage
from app.core.llm_factory import get_chat_model
from app.domain.planner_models import ParsedRequirementsOutput
from app.graph.planner.planner_state import PlannerGraphState
from app.core.model_logging import invoke_model

SYSTEM_PROMPT = """You are an Enterprise Principal Business Analyst.
Extract all functional epics and user stories from the provided PRD document.
Return clean, non-overlapping user stories with clear IDs (US-01, US-02, ...)."""

def parse_requirements_node(state: PlannerGraphState) -> dict:
    llm = get_chat_model(task_type="planner", byok_config=state.get("byok_config"), json_mode=False)
    structured_llm = llm.with_structured_output(ParsedRequirementsOutput)

    prompt = f"Document Title: {state['document_title']}\n\nPRD Content:\n{state['document_text']}"
    result: ParsedRequirementsOutput = invoke_model(structured_llm, [
        SystemMessage(content=SYSTEM_PROMPT),
        HumanMessage(content=prompt),
    ], "planner.requirement_parser")
    return {"stories": result.stories}