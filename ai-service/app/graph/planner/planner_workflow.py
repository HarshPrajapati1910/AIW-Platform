from langgraph.graph import END, START, StateGraph
from app.graph.planner.agents.requirement_parser import parse_requirements_node
from app.graph.planner.agents.resource_allocator import allocate_resources_node
from app.graph.planner.agents.task_decomposer import decompose_tasks_node
from app.graph.planner.planner_state import PlannerGraphState
from app.graph.instrumentation import instrument_sync_node


def build_planner_graph():
    graph = StateGraph(PlannerGraphState)

    graph.add_node("requirement_parser", instrument_sync_node("requirement_parser", parse_requirements_node))
    graph.add_node("task_decomposer", instrument_sync_node("task_decomposer", decompose_tasks_node))
    graph.add_node("resource_allocator", instrument_sync_node("resource_allocator", allocate_resources_node))

    graph.add_edge(START, "requirement_parser")
    graph.add_edge("requirement_parser", "task_decomposer")
    graph.add_edge("task_decomposer", "resource_allocator")
    graph.add_edge("resource_allocator", END)

    return graph.compile()


planner_graph = build_planner_graph()