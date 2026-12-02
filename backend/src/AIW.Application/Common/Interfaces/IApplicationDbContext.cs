using AIW.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AIW.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Document> Documents { get; }
    DbSet<DocumentReviewReport> DocumentReviewReports { get; }
    DbSet<Workspace> Workspaces { get; }
    DbSet<TeamMember> TeamMembers { get; }
    DbSet<ProjectDocument> ProjectDocuments { get; }
    DbSet<WorkTask> WorkTasks { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
