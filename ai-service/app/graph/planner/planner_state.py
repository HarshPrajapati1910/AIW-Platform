from typing import TypedDict
from app.domain.planner_models import PlanRequest, PlanResponse,GeneratedWorkTask, ParsedStory, TeamMemberInput, ParsedRequirementsOutput, DecomposedTasksOutput

class PlannerGraphState(TypedDict):
    document_title: str
    document_text: str
    team_roster: list[TeamMemberInput]
    byok_config: dict | None
    stories: list[ParsedStory]
    tasks: list[GeneratedWorkTask]