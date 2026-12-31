using System.Net.Http.Json;
using System.Diagnostics;
using System.Text.Json;
using AIW.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AIW.Infrastructure.ExternalServices;

public sealed class HttpAiServiceClient(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<HttpAiServiceClient> logger) : IWorkspaceAiClient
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

        var targetUrl = new Uri(client.BaseAddress!, route).ToString();
        var payloadSize = JsonSerializer.SerializeToUtf8Bytes(payload).Length;
        var timer = Stopwatch.StartNew();
        logger.LogInformation(
            "Sending AI service request to {TargetUrl} with serialized payload size {PayloadSizeBytes} bytes",
            targetUrl,
            payloadSize);

        try
        {
            var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);
                timer.Stop();
                logger.LogError(
                    "AI service request to {TargetUrl} returned HTTP {StatusCode} in {ElapsedMilliseconds} ms. Response: {ResponseBody}",
                    targetUrl,
                    (int)response.StatusCode,
                    timer.Elapsed.TotalMilliseconds,
                    responseBody);
                var statusCode = response.StatusCode;
                response.Dispose();
                throw new HttpRequestException(responseBody, null, statusCode);
            }

            timer.Stop();
            logger.LogInformation(
                "AI service request to {TargetUrl} returned HTTP {StatusCode} in {ElapsedMilliseconds} ms",
                targetUrl,
                (int)response.StatusCode,
                timer.Elapsed.TotalMilliseconds);
            return response;
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null)
        {
            logger.LogError(
                ex,
                "AI service request to {TargetUrl} failed after {ElapsedMilliseconds} ms",
                targetUrl,
                timer.Elapsed.TotalMilliseconds);
            throw;
        }
        catch (Exception ex) when (ex is not HttpRequestException { StatusCode: not null })
        {
            logger.LogError(
                ex,
                "AI service request to {TargetUrl} failed after {ElapsedMilliseconds} ms",
                targetUrl,
                timer.Elapsed.TotalMilliseconds);
            throw;
        }
    }
}