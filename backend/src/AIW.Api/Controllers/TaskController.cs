using System.Text.Json;
using AIW.Application.Common.Interfaces;
using AIW.Application.DTOs;
using AIW.Application.Interfaces;
using AIW.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AIW.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/workspaces/{workspaceId:guid}")]
public sealed class TasksController(
    IApplicationDbContext db,
    ICurrentUserContext currentUser,
    IBlobStorageService blobStorage,
    IJobDispatcher jobDispatcher) : ControllerBase
{
    [HttpPost("documents/upload-and-plan")]
    [RequestSizeLimit(10_485_760)] // 10 MB max PRD size
    public async Task<ActionResult<ProjectDocumentDto>> UploadPrdAndEnqueuePlan(
        Guid workspaceId,
        [FromForm] string title,
        IFormFile file,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest("A valid PRD file (.md or .txt) is required.");

        await using var stream = file.OpenReadStream();
        var storagePath = await blobStorage.UploadAsync(workspaceId, file.FileName, stream, ct);

        var projectDoc = new ProjectDocument
        {
            WorkspaceId = workspaceId,
            UploadedByUserId = currentUser.UserId,
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file.FileName) : title.Trim(),
            OriginalFileName = file.FileName,
            ContentType = file.ContentType,
            BlobStoragePath = storagePath,
            PlanningStatus = "Pending"
        };

        db.ProjectDocuments.Add(projectDoc);
        await db.SaveChangesAsync(ct);

        jobDispatcher.EnqueuePrdPlanning(workspaceId, projectDoc.Id);

        return Accepted(new ProjectDocumentDto(
            projectDoc.Id, projectDoc.Title, projectDoc.OriginalFileName,
            projectDoc.PlanningStatus, projectDoc.PlanningError, projectDoc.CreatedAt));
    }

    [HttpGet("documents")]
    public async Task<ActionResult<IReadOnlyList<ProjectDocumentDto>>> GetProjectDocuments(Guid workspaceId, CancellationToken ct)
    {
        var docs = await db.ProjectDocuments
            .AsNoTracking()
            .Where(d => d.WorkspaceId == workspaceId)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new ProjectDocumentDto(d.Id, d.Title, d.OriginalFileName, d.PlanningStatus, d.PlanningError, d.CreatedAt))
            .ToListAsync(ct);

        return Ok(docs);
    }

    [HttpGet("tasks")]
    public async Task<ActionResult<IReadOnlyList<WorkTaskDto>>> GetTasks(Guid workspaceId, CancellationToken ct)
    {
        var tasks = await db.WorkTasks
            .AsNoTracking()
            .Include(t => t.AssignedMember)
            .Where(t => t.WorkspaceId == workspaceId)
            .OrderBy(t => t.TaskCode)
            .ToListAsync(ct);

        return Ok(tasks.Select(t => new WorkTaskDto(
            t.Id,
            t.TaskCode,
            t.StoryId,
            t.Title,
            t.Description,
            t.RequiredRole,
            JsonSerializer.Deserialize<List<string>>(t.SkillTagsJson) ?? [],
            JsonSerializer.Deserialize<List<string>>(t.AcceptanceCriteriaJson) ?? [],
            t.Status,
            t.AssignedMemberId,
            t.AssignedMember?.FullName,
            t.CreatedAt)));
    }

    [HttpPatch("tasks/{taskId:guid}/status")]
    public async Task<IActionResult> UpdateTaskStatus(Guid workspaceId, Guid taskId, [FromBody] UpdateTaskStatusRequest req, CancellationToken ct)
    {
        var task = await db.WorkTasks.FirstOrDefaultAsync(t => t.Id == taskId && t.WorkspaceId == workspaceId, ct);
        if (task is null) return NotFound();

        task.Status = req.Status;
        task.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return NoContent();
    }

    [HttpGet("audits")]
    public async Task<IActionResult> GetWorkspaceAudits(Guid workspaceId, CancellationToken ct)
    {
        var reports = await db.DocumentReviewReports
            .AsNoTracking()
            .Where(r => r.WorkspaceId == workspaceId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);

        return Ok(reports);
    }
}