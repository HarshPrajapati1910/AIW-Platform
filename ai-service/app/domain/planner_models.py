from typing import Literal
from pydantic import BaseModel, Field, field_validator

class TeamMemberInput(BaseModel):
    member_id: str
    full_name: str
    role: Literal["Developer", "Tester", "PM", "ProjectManager", "Architect", "WorkspaceOwner"]
    skills: list[str] = Field(default_factory=list)

class PlanRequest(BaseModel):
    workspace_id: str
    project_document_id: str
    document_title: str
    document_text: str
    team_roster: list[TeamMemberInput] = Field(default_factory=list)
    byok_config: dict | None = None

class ParsedStory(BaseModel):
    story_id: str = Field(description="Short identifier such as US-01")
    epic: str
    title: str
    summary: str

class ParsedRequirementsOutput(BaseModel):
    stories: list[ParsedStory]

class GeneratedWorkTask(BaseModel):
    task_code: str = Field(description="Sequential code like AIW-101")
    story_id: str
    title: str
    description: str
    required_role: str = Field(
        default="Developer",
        description="Role for the task: Developer, Tester, Architect, or ProjectManager.",
    )
    skill_tags: list[str] = Field(default_factory=list)
    acceptance_criteria: list[str] = Field(min_length=1)
    assigned_member_id: str | None = None
    assigned_member_name: str | None = None

    @field_validator("required_role", mode="before")
    @classmethod
    def default_missing_required_role(cls, value: str | None) -> str:
        if value is None or (isinstance(value, str) and not value.strip()):
            return "Developer"
        return value

class DecomposedTasksOutput(BaseModel):
    tasks: list[GeneratedWorkTask]

class PlanResponse(BaseModel):
    workspace_id: str
    project_document_id: str
    stories: list[ParsedStory]
    tasks: list[GeneratedWorkTask]