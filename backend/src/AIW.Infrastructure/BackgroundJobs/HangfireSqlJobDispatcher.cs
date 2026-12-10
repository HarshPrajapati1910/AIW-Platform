using AIW.Application.Interfaces;
using AIW.Application.Services;
using Hangfire;

namespace AIW.Infrastructure.BackgroundJobs;

public sealed class HangfireSqlJobDispatcher(IBackgroundJobClient backgroundJobs) : IJobDispatcher
{
    public string EnqueuePrdPlanning(Guid workspaceId, Guid projectDocumentId)
    {
        return backgroundJobs.Enqueue<WorkspacePlannerService>(
            svc => svc.ExecutePrdPlanningJobAsync(workspaceId, projectDocumentId, CancellationToken.None));
    }

    public string EnqueueGitAudit(Guid workspaceId, Guid? workTaskId, string repoUrl, string branch, string commitSha, int? prNumber)
    {
        return backgroundJobs.Enqueue<GitAuditOrchestrator>(
            svc => svc.ExecuteGitAuditJobAsync(workspaceId, workTaskId, repoUrl, branch, commitSha, prNumber, CancellationToken.None));
    }
}