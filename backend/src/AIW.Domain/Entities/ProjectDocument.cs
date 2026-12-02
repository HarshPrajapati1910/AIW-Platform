namespace AIW.Domain.Entities;

public class ProjectDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public Guid UploadedByUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "text/markdown";
    public string BlobStoragePath { get; set; } = string.Empty;
    public string PlanningStatus { get; set; } = "Pending"; // Pending | Processing | Completed | Failed
    public string? PlanningError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Workspace Workspace { get; set; } = null!;
    public ICollection<WorkTask> GeneratedTasks { get; set; } = new List<WorkTask>();
}