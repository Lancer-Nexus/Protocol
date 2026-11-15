using MessagePack;

namespace LancerNexus.Protocol;

/// <summary>
/// Gateway-authorized event transfer prepare, bound to the exact active Events reservation
/// resolved for the participant. Coordinator must verify the binding against its durable
/// reservation before admitting the normal two-phase transfer.
/// </summary>
[MessagePackObject]
public sealed record EventTransferBindingV1
{
    [Key(0)] public string EventId { get; init; } = "";
    [Key(1)] public Guid ReservationId { get; init; }
    [Key(2)] public long AssignmentRevision { get; init; }

    public bool IsValid() => AdminQuery.ValidIdentifier(EventId) && ReservationId != Guid.Empty &&
        AssignmentRevision > 0;
}

[MessagePackObject]
public sealed record EventTransferPrepareRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public TransferPrepareRequest Transfer { get; init; } = new();
    [Key(2)] public EventTransferBindingV1 Binding { get; init; } = new();

    public bool IsValid() => SchemaVersion == 1 && Transfer is not null &&
        Transfer.IsStructurallyValid() && AdminQuery.ValidIdentifier(Transfer.TargetInstanceId) &&
        Binding is not null && Binding.IsValid();
}
