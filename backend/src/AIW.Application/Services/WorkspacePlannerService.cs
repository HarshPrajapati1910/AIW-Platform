using System.Text.Json;
using AIW.Application.Common.Interfaces;
using AIW.Application.Interfaces;
using AIW.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AIW.Application.Services;

public sealed class WorkspacePlannerService(
    IApplicationDbContext db,
    IBlobStorageService blobStorage,
    IWorkspaceAiClient aiClient)
{
    public async Task ExecutePrdPlanningJobAsync(Guid workspaceId, Guid projectDocumentId, CancellationToken ct = default)
    {
        var doc = await db.ProjectDocuments
            .Include(d => d.Workspace)
                .ThenInclude(w => w.Members)
            .FirstOrDefaultAsync(d => d.Id == projectDocumentId && d.WorkspaceId == workspaceId, ct);

        if (doc is null) return;

        var createdTasks = new List<WorkTask>();

        try
        {
            doc.PlanningStatus = "Processing";
            await db.SaveChangesAsync(ct);

            var prdText = await blobStorage.ReadAsTextAsync(doc.BlobStoragePath, ct);

            var payload = new
            {
                workspace_id = workspaceId.ToString(),
                project_document_id = projectDocumentId.ToString(),
                document_title = doc.Title,
                document_text = prdText,
                team_roster = doc.Workspace.Members.Select(m => new
                {
                    member_id = m.Id.ToString(),
                    full_name = m.FullName,
                    role = m.Role,
                    skills = JsonSerializer.Deserialize<List<string>>(m.SkillsJson) ?? []
                }).ToList()
            };

            var planResult = await aiClient.GenerateWorkspacePlanAsync(payload, ct);
            if (planResult?.Tasks is not null)
            {
                foreach (var t in planResult.Tasks)
                {
                    Guid.TryParse(t.AssignedMemberId, out var parsedMemberId);

                    var workTask = new WorkTask
                    {
                        WorkspaceId = workspaceId,
                        ProjectDocumentId = projectDocumentId,
                        TaskCode = string.IsNullOrWhiteSpace(t.TaskCode)
                            ? $"AIW-{Guid.NewGuid():N}"[..32]
                            : t.TaskCode,
                        StoryId = string.IsNullOrWhiteSpace(t.StoryId) ? "UNKNOWN" : t.StoryId,
                        Title = string.IsNullOrWhiteSpace(t.Title) ? "Untitled task" : t.Title,
                        Description = t.Description ?? string.Empty,
                        RequiredRole = string.IsNullOrWhiteSpace(t.RequiredRole) ? "Developer" : t.RequiredRole,
                        SkillTagsJson = JsonSerializer.Serialize(t.SkillTags ?? []),
                        AcceptanceCriteriaJson = JsonSerializer.Serialize(t.AcceptanceCriteria ?? []),
                        Status = "Backlog",
                        AssignedMemberId = parsedMemberId == Guid.Empty ? null : parsedMemberId
                    };
                    createdTasks.Add(workTask);
                    db.WorkTasks.Add(workTask);
                }
            }

            doc.PlanningStatus = "Completed";
            doc.PlanningError = null;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            db.WorkTasks.RemoveRange(createdTasks);
            doc.PlanningStatus = "Failed";
            doc.PlanningError = ex.Message;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }
}