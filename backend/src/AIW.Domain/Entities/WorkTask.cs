namespace AIW.Domain.Entities;

public class WorkTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectDocumentId { get; set; }
    public string TaskCode { get; set; } = string.Empty; // e.g., AIW-101
    public string StoryId { get; set; } = string.Empty;  // e.g., US-01
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RequiredRole { get; set; } = "Developer"; // Developer | Tester
    public string SkillTagsJson { get; set; } = "[]";
    public string AcceptanceCriteriaJson { get; set; } = "[]";
    public string Status { get; set; } = "Backlog"; // Backlog | InProgress | InReview | Verified
    public Guid? AssignedMemberId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Workspace Workspace { get; set; } = null!;
    public ProjectDocument? ProjectDocument { get; set; }
    public TeamMember? AssignedMember { get; set; }
}