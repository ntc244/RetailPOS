namespace RetailPOS.Application.AuditLogs.DTOs;

public sealed class AuditLogItemDto
{
    public long AuditLogId { get; init; }

    public string StoreCode { get; init; } = string.Empty;

    public int? ActorUserId { get; init; }

    public string? ActorUserName { get; init; }

    public string ActionCode { get; init; } = string.Empty;

    public string EntityType { get; init; } = string.Empty;

    public string EntityId { get; init; } = string.Empty;

    public string Outcome { get; init; } = string.Empty;

    public string DetailsJson { get; init; } = "{}";

    public string RequestId { get; init; } = string.Empty;

    public DateTimeOffset OccurredAt { get; init; }
}

public sealed class AuditLogQueryRequestDto
{
    public string? ActionCode { get; init; }

    public string? EntityType { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

public sealed class AuditLogPagedResultDto
{
    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }

    public IReadOnlyList<AuditLogItemDto> Items { get; init; } = [];
}