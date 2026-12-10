namespace AIW.Application.Interfaces;

public interface IWorkspaceAiClient
{
    Task<AiPlanResponse?> GenerateWorkspacePlanAsync(object payload, CancellationToken ct = default);
    Task<string> AuditGitPullRequestAsync(object payload, CancellationToken ct = default);
}

public sealed record AiPlanResponse(List<AiGeneratedTask> Tasks);
public sealed record AiGeneratedTask(
    string TaskCode,
    string StoryId,
    string Title,
    string Description,
    string RequiredRole,
    List<string>? SkillTags,
    List<string>? AcceptanceCriteria,
    string? AssignedMemberId);