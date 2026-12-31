namespace AIW.Api.Services;

public sealed record ClientLogEntry(
    string Level,
    string Source,
    string Message,
    string? Url,
    int? StatusCode,
    string? Details,
    DateTimeOffset? Timestamp);
