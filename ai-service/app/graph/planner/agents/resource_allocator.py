from app.domain.planner_models import GeneratedWorkTask, TeamMemberInput
from app.graph.planner.planner_state import PlannerGraphState


def allocate_resources_node(state: PlannerGraphState) -> dict:
    roster: list[TeamMemberInput] = state.get("team_roster", [])
    tasks: list[GeneratedWorkTask] = state.get("tasks", [])

    if not roster:
        return {"tasks": tasks}

    # Track assigned task counts per member for round-robin load balancing on ties
    assignment_counts: dict[str, int] = {m.member_id: 0 for m in roster}

    for task in tasks:
        candidates = [m for m in roster if m.role == task.required_role]
        if not candidates:
            continue

        task_skills = {s.strip().lower() for s in task.skill_tags}

        def score_member(member: TeamMemberInput) -> tuple[int, int]:
            member_skills = {s.strip().lower() for s in member.skills}
            skill_overlap = len(task_skills & member_skills)
            # Maximize skill overlap, minimize current assigned workload
            return (skill_overlap, -assignment_counts[member.member_id])

        best_member = max(candidates, key=score_member)
        task.assigned_member_id = best_member.member_id
        task.assigned_member_name = best_member.full_name
        assignment_counts[best_member.member_id] += 1

    return {"tasks": tasks}