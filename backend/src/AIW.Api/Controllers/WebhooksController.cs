using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AIW.Application.Common.Interfaces;
using AIW.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AIW.Api.Controllers;

[AllowAnonymous]
[ApiController]
[Route("api/webhooks")]
public sealed partial class WebhooksController(
    IApplicationDbContext db,
    IJobDispatcher jobDispatcher) : ControllerBase
{
    [GeneratedRegex(@"\b([A-Z]{2,6}-\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TaskCodeRegex();

    [HttpPost("github/{workspaceId:guid}")]
    public async Task<IActionResult> ReceiveGitHubWebhook(Guid workspaceId, CancellationToken ct)
    {
        var workspace = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workspaceId, ct);
        if (workspace is null) return NotFound();

        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawBody = await reader.ReadToEndAsync(ct);

        // 1. Verify HMAC-SHA256 Signature (X-Hub-Signature-256)
        var signatureHeader = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
        if (!IsValidGitHubSignature(rawBody, workspace.WebhookSecret, signatureHeader))
            return Unauthorized("Invalid webhook HMAC signature.");

        var eventType = Request.Headers["X-GitHub-Event"].FirstOrDefault();
        if (eventType != "pull_request")
            return Ok(new { ignored = true, reason = $"Event '{eventType}' does not trigger PR audit." });

        using var jsonDoc = JsonDocument.Parse(rawBody);
        var root = jsonDoc.RootElement;
        var action = root.GetProperty("action").GetString();

        if (action is not ("opened" or "synchronize" or "reopened"))
            return Ok(new { ignored = true, reason = $"PR action '{action}' ignored." });

        var pr = root.GetProperty("pull_request");
        var prNumber = pr.GetProperty("number").GetInt32();
        var prTitle = pr.GetProperty("title").GetString() ?? string.Empty;
        var head = pr.GetProperty("head");
        var branch = head.GetProperty("ref").GetString() ?? "main";
        var commitSha = head.GetProperty("sha").GetString() ?? string.Empty;
        var repoUrl = root.GetProperty("repository").GetProperty("clone_url").GetString()
                      ?? workspace.GitRepoUrl
                      ?? string.Empty;

        // 2. Auto-link PR to WorkTask if PR title or branch mentions a TaskCode (e.g., "feat/AIW-101-stripe")
        Guid? matchedTaskId = null;
        var match = TaskCodeRegex().Match($"{prTitle} {branch}");
        if (match.Success)
        {
            var extractedCode = match.Groups[1].Value.ToUpperInvariant();
            var task = await db.WorkTasks.AsNoTracking()
                .FirstOrDefaultAsync(t => t.WorkspaceId == workspaceId && t.TaskCode == extractedCode, ct);
            matchedTaskId = task?.Id;
        }

        // 3. Enqueue asynchronously to Hangfire and return 202 Accepted immediately (<100ms)
        var jobId = jobDispatcher.EnqueueGitAudit(workspaceId, matchedTaskId, repoUrl, branch, commitSha, prNumber);
        return Accepted(new { jobId, matchedTaskId, prNumber, commitSha });
    }

    private static bool IsValidGitHubSignature(string payload, string secret, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256="))
            return false;

        var expectedHex = signatureHeader["sha256=".Length..];
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        var actualHex = Convert.ToHexString(hashBytes).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actualHex),
            Encoding.UTF8.GetBytes(expectedHex.ToLowerInvariant()));
    }
}