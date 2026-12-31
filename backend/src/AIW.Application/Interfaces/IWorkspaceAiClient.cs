using System.Text.Json.Serialization;

namespace AIW.Application.Interfaces;

public interface IWorkspaceAiClient
{
    Task<AiPlanResponse?> GenerateWorkspacePlanAsync(object payload, CancellationToken ct = default);
    Task<string> AuditGitPullRequestAsync(object payload, CancellationToken ct = default);
}

public sealed record AiPlanResponse(
    [property: JsonPropertyName("tasks")] List<AiGeneratedTask> Tasks);

public sealed record AiGeneratedTask(
    [property: JsonPropertyName("task_code")] string TaskCode,
    [property: JsonPropertyName("story_id")] string StoryId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("required_role")] string? RequiredRole,
    [property: JsonPropertyName("skill_tags")] List<string>? SkillTags,
    [property: JsonPropertyName("acceptance_criteria")] List<string>? AcceptanceCriteria,
    [property: JsonPropertyName("assigned_member_id")] string? AssignedMemberId);