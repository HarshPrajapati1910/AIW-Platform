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
[Route("api/workspaces")]
public sealed class WorkspacesController(IApplicationDbContext db, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WorkspaceDto>>> GetMyWorkspaces(CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var workspaces = await db.Workspaces
            .AsNoTracking()
            .Where(w => w.OwnerUserId == userId || w.Members.Any(m => m.UserId == userId))
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new WorkspaceDto(w.Id, w.Name, w.Description, w.GitRepoUrl, w.DefaultBranch, w.WebhookSecret, w.CreatedAt))
            .ToListAsync(ct);

        return Ok(workspaces);
    }

    [HttpPost]
    public async Task<ActionResult<WorkspaceDto>> CreateWorkspace([FromBody] CreateWorkspaceRequest req, CancellationToken ct)
    {
        var workspace = new Workspace
        {
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            OwnerUserId = currentUser.UserId,
            GitRepoUrl = req.GitRepoUrl?.Trim(),
            DefaultBranch = string.IsNullOrWhiteSpace(req.DefaultBranch) ? "main" : req.DefaultBranch.Trim()
        };

        db.Workspaces.Add(workspace);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetMyWorkspaces), new { id = workspace.Id },
            new WorkspaceDto(workspace.Id, workspace.Name, workspace.Description, workspace.GitRepoUrl, workspace.DefaultBranch, workspace.WebhookSecret, workspace.CreatedAt));
    }

    [HttpGet("{workspaceId:guid}/members")]
    public async Task<ActionResult<IReadOnlyList<TeamMemberDto>>> GetMembers(Guid workspaceId, CancellationToken ct)
    {
        var members = await db.TeamMembers
            .AsNoTracking()
            .Where(m => m.WorkspaceId == workspaceId)
            .OrderBy(m => m.FullName)
            .ToListAsync(ct);

        return Ok(members.Select(m => new TeamMemberDto(
            m.Id, m.FullName, m.Email, m.Role,
            JsonSerializer.Deserialize<List<string>>(m.SkillsJson) ?? [],
            m.JoinedAt)));
    }

    [HttpPost("{workspaceId:guid}/members")]
    public async Task<ActionResult<TeamMemberDto>> AddMember(Guid workspaceId, [FromBody] AddTeamMemberRequest req, CancellationToken ct)
    {
        var workspace = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == workspaceId && w.OwnerUserId == currentUser.UserId, ct);
        if (workspace is null) return NotFound("Workspace not found or access denied.");

        var member = new TeamMember
        {
            WorkspaceId = workspaceId,
            FullName = req.FullName.Trim(),
            Email = req.Email.Trim().ToLowerInvariant(),
            Role = req.Role,
            SkillsJson = JsonSerializer.Serialize(req.Skills ?? [])
        };

        db.TeamMembers.Add(member);
        await db.SaveChangesAsync(ct);

        return Ok(new TeamMemberDto(member.Id, member.FullName, member.Email, member.Role, req.Skills ?? [], member.JoinedAt));
    }
}