using MessagePack;

namespace LancerNexus.Protocol;

public enum EventParticipantStatusV1 : byte
{
    Present = 1,
    Withdrawn = 2,
    Disqualified = 3,
    Completed = 4,
    NoShow = 5
}

public enum EventParticipantStatusReportStatusV1 : byte
{
    Accepted = 1,
    AlreadyAccepted = 2,
    Denied = 3,
    EventNotFound = 4,
    Conflict = 5,
    Invalid = 6,
    Unavailable = 7
}

public enum EventParticipantStatusSnapshotStatusV1 : byte
{
    Available = 1,
    Denied = 2,
    EventNotFound = 3,
    Invalid = 4,
    Unavailable = 5
}

[MessagePackObject]
public sealed record EventParticipantStatusSnapshotEntryV1
{
    [Key(0)] public Guid AccountId { get; init; }
    [Key(1)] public long CharacterId { get; init; }
    [Key(2)] public EventParticipantStatusV1? Status { get; init; }
    [Key(3)] public DateTimeOffset? UpdatedAtUtc { get; init; }

    public bool IsValid() => AccountId != Guid.Empty && CharacterId > 0 &&
        (Status is null ? UpdatedAtUtc is null : Enum.IsDefined(Status.Value) && UpdatedAtUtc?.Offset == TimeSpan.Zero);
}

/// <summary>Durable participant state returned only to the event's active assigned instance.</summary>
[MessagePackObject]
public sealed record EventParticipantStatusSnapshotV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public string EventId { get; init; } = "";
    [Key(2)] public long EventRevision { get; init; }
    [Key(3)] public long AssignmentRevision { get; init; }
    [Key(4)] public string InstanceId { get; init; } = "";
    [Key(5)] public EventParticipantStatusSnapshotEntryV1[] Participants { get; init; } = [];

    public bool IsValid() => SchemaVersion == 1 && AdminQuery.ValidIdentifier(EventId) && EventRevision > 0 &&
        AssignmentRevision > 0 && AssignmentRevision <= EventRevision && AdminQuery.ValidIdentifier(InstanceId) &&
        Participants is { Length: > 0 and <= 200 } && Participants.All(p => p is not null && p.IsValid()) &&
        Participants.Select(p => p.AccountId).Distinct().Count() == Participants.Length &&
        Participants.Select(p => p.CharacterId).Distinct().Count() == Participants.Length;
}

[MessagePackObject]
public sealed record EventParticipantStatusSnapshotDecisionV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public EventParticipantStatusSnapshotStatusV1 Status { get; init; }
    [Key(2)] public EventParticipantStatusSnapshotV1? Snapshot { get; init; }
    [Key(3)] public string? ErrorCode { get; init; }

    public bool IsValid() => SchemaVersion == 1 && Enum.IsDefined(Status) &&
        (Status == EventParticipantStatusSnapshotStatusV1.Available
            ? Snapshot is { } snapshot && snapshot.IsValid() && ErrorCode is null
            : Snapshot is null && ErrorCode is { Length: > 0 and <= 96 } && AdminQuery.ValidIdentifier(ErrorCode));
}

[MessagePackObject]
public sealed record EventParticipantStatusUpdateV1
{
    [Key(0)] public Guid AccountId { get; init; }
    [Key(1)] public long CharacterId { get; init; }
    [Key(2)] public EventParticipantStatusV1 Status { get; init; }

    public bool IsValid() => AccountId != Guid.Empty && CharacterId > 0 &&
        Status is EventParticipantStatusV1.Present or EventParticipantStatusV1.Withdrawn or
            EventParticipantStatusV1.Disqualified;
}

[MessagePackObject]
public sealed record EventParticipantStatusReportRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid RequestId { get; init; }
    [Key(2)] public Guid CorrelationId { get; init; }
    [Key(3)] public string EventId { get; init; } = "";
    [Key(4)] public long EventRevision { get; init; }
    [Key(5)] public string InstanceId { get; init; } = "";
    [Key(6)] public EventParticipantStatusUpdateV1[] Participants { get; init; } = [];

    public bool IsValid() => SchemaVersion == 1 && RequestId != Guid.Empty && CorrelationId != Guid.Empty &&
        AdminQuery.ValidIdentifier(EventId) && EventRevision > 0 && AdminQuery.ValidIdentifier(InstanceId) &&
        Participants is { Length: > 0 and <= 200 } && Participants.All(p => p is not null && p.IsValid()) &&
        Participants.Select(p => p.AccountId).Distinct().Count() == Participants.Length &&
        Participants.Select(p => p.CharacterId).Distinct().Count() == Participants.Length;
}

[MessagePackObject]
public sealed record EventParticipantStatusReportDecisionV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid RequestId { get; init; }
    [Key(2)] public Guid CorrelationId { get; init; }
    [Key(3)] public EventParticipantStatusReportStatusV1 Status { get; init; }
    [Key(4)] public string? ErrorCode { get; init; }

    public bool IsValid() => SchemaVersion == 1 && RequestId != Guid.Empty && CorrelationId != Guid.Empty &&
        Enum.IsDefined(Status) &&
        (Status is EventParticipantStatusReportStatusV1.Accepted or
            EventParticipantStatusReportStatusV1.AlreadyAccepted
            ? ErrorCode is null
            : ErrorCode is { Length: > 0 and <= 96 } && AdminQuery.ValidIdentifier(ErrorCode));
}
