using System.Collections.Concurrent;
using System.Diagnostics;
using Hangfire.Common;
using Hangfire.Server;

namespace AIW.Api.Services;

public sealed class StructuredHangfireJobFilter(ILogger<StructuredHangfireJobFilter> logger) : IServerFilter
{
    private readonly ConcurrentDictionary<string, Stopwatch> _jobTimers = new();

    public void OnPerforming(PerformingContext context)
    {
        var jobId = context.BackgroundJob.Id;
        var job = context.BackgroundJob.Job;
        var arguments = GetRelevantArguments(job);
        _jobTimers[jobId] = Stopwatch.StartNew();

        logger.LogInformation(
            "Hangfire job {JobId} ({JobType}) started with arguments {@JobArguments} at {StartedAtUtc}",
            jobId,
            job.Type.FullName,
            arguments,
            DateTimeOffset.UtcNow);
    }

    public void OnPerformed(PerformedContext context)
    {
        var jobId = context.BackgroundJob.Id;
        var job = context.BackgroundJob.Job;
        var elapsedMilliseconds = _jobTimers.TryRemove(jobId, out var timer)
            ? timer.Elapsed.TotalMilliseconds
            : 0;

        if (context.Exception is not null)
        {
            logger.LogError(
                context.Exception,
                "Hangfire job {JobId} ({JobType}) failed after {ElapsedMilliseconds} ms",
                jobId,
                job.Type.FullName,
                elapsedMilliseconds);
            return;
        }

        logger.LogInformation(
            "Hangfire job {JobId} ({JobType}) completed in {ElapsedMilliseconds} ms",
            jobId,
            job.Type.FullName,
            elapsedMilliseconds);
    }

    private static Dictionary<string, object?> GetRelevantArguments(Job job)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "workspaceId",
            "projectDocumentId",
            "documentId",
            "workTaskId",
            "prNumber"
        };
        var parameters = job.Method.GetParameters();
        return parameters
            .Select((parameter, index) => (parameter, index))
            .Where(item => names.Contains(item.parameter.Name ?? string.Empty) && item.index < job.Args.Count)
            .ToDictionary(
                item => item.parameter.Name!,
                item => (object?)job.Args[item.index],
                StringComparer.OrdinalIgnoreCase);
    }
}
