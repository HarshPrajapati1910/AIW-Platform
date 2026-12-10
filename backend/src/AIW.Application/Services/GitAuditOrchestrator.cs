using System.Text.Json;
using AIW.Application.Common.Interfaces;
using AIW.Application.Interfaces;
using AIW.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AIW.Application.Services;

public sealed class GitAuditOrchestrator(
    IApplicationDbContext db,
    IWorkspaceAiClient aiClient)
{
    public async Task ExecuteGitAuditJobAsync(
        Guid workspaceId,
        Guid? workTaskId,
        string repoUrl,
        string branch,
        string commitSha,
        int? prNumber,
        CancellationToken ct = default)
    {
        var alreadyAudited = await db.DocumentReviewReports
            .AnyAsync(r => r.WorkspaceId == workspaceId && r.CommitSha == commitSha && r.PullRequestNumber == prNumber, ct);

        if (alreadyAudited) return;

        WorkTask? linkedTask = null;
        if (workTaskId.HasValue)
        {
            linkedTask = await db.WorkTasks.FirstOrDefaultAsync(t => t.Id == workTaskId.Value, ct);
        }

        var criteria = linkedTask is not null
            ? JsonSerializer.Deserialize<List<string>>(linkedTask.AcceptanceCriteriaJson) ?? []
            : [];

        var payload = new
        {
            workspace_id = workspaceId.ToString(),
            work_task_id = workTaskId?.ToString(),
            task_title = linkedTask?.Title,
            acceptance_criteria = criteria,
            repo_url = repoUrl,
            branch,
            commit_sha = commitSha,
            pull_request_number = prNumber
        };

        var rawResultJson = await aiClient.AuditGitPullRequestAsync(payload, ct);

        var report = DocumentReviewReport.CreateGitAuditReport(
            workspaceId: workspaceId,
            workTaskId: workTaskId,
            repoUrl: repoUrl,
            branchName: branch,
            commitSha: commitSha,
            pullRequestNumber: prNumber,
            overallScore: 0,
            executiveSummary: $"Ephemeral Git audit for PR #{prNumber?.ToString() ?? "N/A"} ({commitSha[..Math.Min(7, commitSha.Length)]})",
            securityScore: 0,
            performanceScore: 0,
            architectureScore: 0,
            traceabilitySummaryJson: rawResultJson);

        db.DocumentReviewReports.Add(report);

        if (linkedTask is not null && linkedTask.Status == "InProgress")
        {
            linkedTask.Status = "InReview";
            linkedTask.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }
}