using AIW.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AIW.Infrastructure.Persistence.Configurations;

public sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.HasIndex(w => w.OwnerUserId);
        builder.Property(w => w.Name).HasMaxLength(200).IsRequired();
        builder.Property(w => w.DefaultBranch).HasMaxLength(100).IsRequired();
        builder.Property(w => w.WebhookSecret).HasMaxLength(128).IsRequired();
    }
}

public sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.HasIndex(m => new { m.WorkspaceId, m.Email }).IsUnique();
        builder.Property(m => m.FullName).HasMaxLength(150).IsRequired();
        builder.Property(m => m.Email).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Role).HasMaxLength(50).IsRequired();

        builder.HasOne(m => m.Workspace)
            .WithMany(w => w.Members)
            .HasForeignKey(m => m.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ProjectDocumentConfiguration : IEntityTypeConfiguration<ProjectDocument>
{
    public void Configure(EntityTypeBuilder<ProjectDocument> builder)
    {
        builder.HasIndex(d => d.WorkspaceId);
        builder.Property(d => d.Title).HasMaxLength(250).IsRequired();
        builder.Property(d => d.OriginalFileName).HasMaxLength(255).IsRequired();
        builder.Property(d => d.BlobStoragePath).HasMaxLength(500).IsRequired();
        builder.Property(d => d.PlanningStatus).HasMaxLength(50).IsRequired();

        builder.HasOne(d => d.Workspace)
            .WithMany(w => w.ProjectDocuments)
            .HasForeignKey(d => d.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class WorkTaskConfiguration : IEntityTypeConfiguration<WorkTask>
{
    public void Configure(EntityTypeBuilder<WorkTask> builder)
    {
        builder.HasIndex(t => new { t.WorkspaceId, t.TaskCode });
        builder.Property(t => t.TaskCode).HasMaxLength(32).IsRequired();
        builder.Property(t => t.StoryId).HasMaxLength(32).IsRequired();
        builder.Property(t => t.Title).HasMaxLength(300).IsRequired();
        builder.Property(t => t.RequiredRole).HasMaxLength(50).IsRequired();
        builder.Property(t => t.Status).HasMaxLength(50).IsRequired();

        builder.HasOne(t => t.Workspace)
            .WithMany(w => w.Tasks)
            .HasForeignKey(t => t.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // NoAction prevents SQL Server multiple cascade path errors
        builder.HasOne(t => t.ProjectDocument)
            .WithMany(d => d.GeneratedTasks)
            .HasForeignKey(t => t.ProjectDocumentId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(t => t.AssignedMember)
            .WithMany()
            .HasForeignKey(t => t.AssignedMemberId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}