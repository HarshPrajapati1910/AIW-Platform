ROLE_ALIASES = {
    "developer": "Developer",
    "dev": "Developer",
    "engineer": "Developer",
    "tester": "Tester",
    "qa": "Tester",
    "test": "Tester",
    "sdet": "Tester",
    "projectmanager": "ProjectManager",
    "project manager": "ProjectManager",
    "pm": "ProjectManager",
    "product manager": "ProjectManager",
    "architect": "Architect",
    "arch": "Architect",
    "system architect": "Architect",
}

TESTER_KEYWORDS = (
    "playwright",
    "selenium",
    "e2e",
    "integration test",
    "qa",
    "verify",
    "test the",
)

ARCHITECT_KEYWORDS = (
    "architecture",
    "system design",
    "security design",
    "schema design",
    "threat model",
)

PROJECT_MANAGER_KEYWORDS = (
    "release plan",
    "requirements",
    "sprint",
    "roadmap",
    "stakeholder",
)


def normalize_role_name(role: str | None) -> str | None:
    if not role:
        return None
    return ROLE_ALIASES.get(role.strip().casefold())


def normalize_task_role(role: str | None, title: str, description: str) -> str:
    normalized_role = normalize_role_name(role) or "Developer"
    if normalized_role != "Developer":
        return normalized_role

    task_text = f"{title} {description}".casefold()
    if any(keyword in task_text for keyword in TESTER_KEYWORDS):
        return "Tester"
    if any(keyword in task_text for keyword in ARCHITECT_KEYWORDS):
        return "Architect"
    if any(keyword in task_text for keyword in PROJECT_MANAGER_KEYWORDS):
        return "ProjectManager"
    return "Developer"
