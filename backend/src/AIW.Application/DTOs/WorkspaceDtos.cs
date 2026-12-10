namespace AIW.Application.DTOs;

public record CreateWorkspaceRequest(string Name, string? Description, string? GitRepoUrl, string? DefaultBranch);
public record WorkspaceDto(Guid Id, string Name, string? Description, string? GitRepoUrl, string DefaultBranch, string WebhookSecret, DateTime CreatedAt);

public record AddTeamMemberRequest(string FullName, string Email, string Role, List<string> Skills);
public record TeamMemberDto(Guid Id, string FullName, string Email, string Role, List<string> Skills, DateTime JoinedAt);

public record ProjectDocumentDto(Guid Id, string Title, string OriginalFileName, string PlanningStatus, string? PlanningError, DateTime CreatedAt);

public record WorkTaskDto(
    Guid Id,
    string TaskCode,
    string StoryId,
    string Title,
    string Description,
    string RequiredRole,
    List<string> SkillTags,
    List<string> AcceptanceCriteria,
    string Status,
    Guid? AssignedMemberId,
    string? AssignedMemberName,
    DateTime CreatedAt);

public record UpdateTaskStatusRequest(string Status);