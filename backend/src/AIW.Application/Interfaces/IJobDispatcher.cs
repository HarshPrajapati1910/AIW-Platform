namespace AIW.Application.Interfaces;

public interface IJobDispatcher
{
    string EnqueuePrdPlanning(Guid workspaceId, Guid projectDocumentId);
    string EnqueueGitAudit(Guid workspaceId, Guid? workTaskId, string repoUrl, string branch, string commitSha, int? prNumber);
}