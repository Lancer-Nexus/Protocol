using MessagePack;

namespace LancerNexus.Protocol;

public enum EventParticipantPlacementStatusV1 : byte
{
    Assigned = 1,
    LeaseConflict = 2,
    EventNotFound = 3,
    NotRegistered = 4,
    ParticipantIneligible = 5,
    EventUnavailable = 6,
    AssignmentUnavailable = 7,
    Conflict = 8,
    Invalid = 9,
    Unavailable = 10
}

/// <summary>
/// Gateway-attested request to resolve the active event assignment for a participant.
/// Gateway must authenticate the session and re-check the current MySQL character lease
/// before sending this request. Events verifies the registration identity and current
/// assignment. This is a read-only resolution request; it does not reserve or execute a
/// transfer. The RequestId and CorrelationId let Gateway correlate the response to the
/// exact lease snapshot it validated.
/// </summary>
[MessagePackObject]
public sealed record EventParticipantPlacementRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid RequestId { get; init; }
    [Key(2)] public Guid CorrelationId { get; init; }
    [Key(3)] public string EventId { get; init; } = "";
    [Key(4)] public Guid AccountId { get; init; }
    [Key(5)] public Guid SessionId { get; init; }
    [Key(6)] public long CharacterId { get; init; }
    [Key(7)] public long LeaseVersion { get; init; }
    [Key(8)] public string CurrentInstanceId { get; init; } = "";

    public bool IsValid() => SchemaVersion == 1 && RequestId != Guid.Empty && CorrelationId != Guid.Empty &&
        AdminQuery.ValidIdentifier(EventId) && AccountId != Guid.Empty && SessionId != Guid.Empty &&
        CharacterId > 0 && LeaseVersion > 0 && AdminQuery.ValidIdentifier(CurrentInstanceId);
}

/// <summary>
/// Assignment resolution bound to the exact Gateway lease version and persisted event
/// reservation. A consumer must re-check authorization and lease ownership before creating
/// a normal fenced transfer; returning an assignment does not move or freeze a character.
/// </summary>
[MessagePackObject]
public sealed record EventParticipantPlacementDecisionV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid RequestId { get; init; }
    [Key(2)] public Guid CorrelationId { get; init; }
    [Key(3)] public EventParticipantPlacementStatusV1 Status { get; init; }
    [Key(4)] public long? LeaseVersion { get; init; }
    [Key(5)] public Guid? RegistrationId { get; init; }
    [Key(6)] public long? EventRevision { get; init; }
    [Key(7)] public NexusEventPhase? Phase { get; init; }
    [Key(8)] public long? AssignmentRevision { get; init; }
    [Key(9)] public Guid? ReservationId { get; init; }
    [Key(10)] public string? InstanceId { get; init; }
    [Key(11)] public string? SystemId { get; init; }
    [Key(12)] public string? Endpoint { get; init; }
    [Key(13)] public DateTimeOffset? StartsUtc { get; init; }
    [Key(14)] public DateTimeOffset? EndsUtc { get; init; }
    [Key(15)] public string? ErrorCode { get; init; }

    public bool IsValid() => SchemaVersion == 1 && RequestId != Guid.Empty && CorrelationId != Guid.Empty &&
        Enum.IsDefined(Status) &&
        (Status == EventParticipantPlacementStatusV1.Assigned
            ? LeaseVersion is > 0 && RegistrationId is { } registrationId && registrationId != Guid.Empty &&
              EventRevision is { } eventRevision && eventRevision > 0 &&
              (Phase is NexusEventPhase.Ready or NexusEventPhase.Locked or NexusEventPhase.Running) &&
              AssignmentRevision is { } assignmentRevision && assignmentRevision > 0 &&
              assignmentRevision <= eventRevision &&
              ReservationId is { } reservationId && reservationId != Guid.Empty &&
              AdminQuery.ValidIdentifier(InstanceId) && AdminQuery.ValidIdentifier(SystemId) &&
              Endpoint is { Length: > 0 and <= 512 } endpoint && !endpoint.Any(char.IsControl) &&
              StartsUtc is { } starts && EndsUtc is { } ends && starts.Offset == TimeSpan.Zero &&
              ends.Offset == TimeSpan.Zero && ends > starts &&
              ErrorCode is null
            : (LeaseVersion is null or > 0) && RegistrationId is null && EventRevision is null && Phase is null && AssignmentRevision is null &&
              ReservationId is null && InstanceId is null && SystemId is null && Endpoint is null &&
              StartsUtc is null && EndsUtc is null && ErrorCode is { Length: > 0 and <= 96 } &&
              AdminQuery.ValidIdentifier(ErrorCode));
}
