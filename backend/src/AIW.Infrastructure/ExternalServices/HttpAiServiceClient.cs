using System.Net.Http.Json;
using AIW.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AIW.Infrastructure.ExternalServices;

public sealed class HttpAiServiceClient(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : IWorkspaceAiClient
{
    public async Task<AiPlanResponse?> GenerateWorkspacePlanAsync(object payload, CancellationToken ct = default)
    {
        using var response = await SendPostAsync("/v1/documents/plan", payload, ct);
        return await response.Content.ReadFromJsonAsync<AiPlanResponse>(cancellationToken: ct);
    }

    public async Task<string> AuditGitPullRequestAsync(object payload, CancellationToken ct = default)
    {
        using var response = await SendPostAsync("/v1/audit/git-pr", payload, ct);
        return await response.Content.ReadAsStringAsync(ct);
    }

    private async Task<HttpResponseMessage> SendPostAsync(string route, object payload, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("AiService");
        using var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Internal-Key", configuration["AiService:InternalApiKey"] ?? "dev-internal-secret-key");

        var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return response;
    }
}