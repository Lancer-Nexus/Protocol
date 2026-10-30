using MessagePack;

namespace LancerNexus.Protocol;

public enum PartyMutationKindV1 : byte
{
    Create = 1,
    InviteCharacter = 2,
    AcceptInvitation = 3,
    DeclineInvitation = 4,
    Leave = 5,
    RemoveMember = 6,
    TransferLeadership = 7,
    Disband = 8
}

public enum PartyMutationStatusV1 : byte
{
    Applied = 1,
    Duplicate = 2,
    Rejected = 3,
    NotFound = 4,
    Conflict = 5,
    SessionRejected = 6,
    PermissionDenied = 7,
    Unavailable = 8
}

public static class PartyContractValidation
{
    public const int MaximumMembers = 8;
    public const int MaximumInvitations = 100;
}

/// <summary>One durable group mutation, authorized by the current Gateway session and character lease.</summary>
[MessagePackObject]
public sealed record PartyMutationRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public Guid AccountId { get; init; }
    [Key(4)] public Guid SessionId { get; init; }
    [Key(5)] public long ActorCharacterId { get; init; }
    [Key(6)] public Guid? PartyId { get; init; }
    [Key(7)] public PartyMutationKindV1 Mutation { get; init; }
    [Key(8)] public long? TargetCharacterId { get; init; }
    [Key(9)] public Guid? InvitationId { get; init; }
    [Key(10)] public string IdempotencyKey { get; init; } = "";

    public bool IsValid()
    {
        if (SchemaVersion != 1 || CorrelationId == Guid.Empty || OperationId == Guid.Empty ||
            AccountId == Guid.Empty || SessionId == Guid.Empty || ActorCharacterId <= 0 ||
            !Enum.IsDefined(Mutation) || PartyId == Guid.Empty || TargetCharacterId is <= 0 ||
            InvitationId == Guid.Empty || !SocialContractValidation.ValidIdempotencyKey(IdempotencyKey))
            return false;

        return Mutation switch
        {
            PartyMutationKindV1.Create => PartyId is null && TargetCharacterId is null && InvitationId is null,
            PartyMutationKindV1.InviteCharacter => PartyId is not null && TargetCharacterId is not null &&
                TargetCharacterId != ActorCharacterId && InvitationId is null,
            PartyMutationKindV1.AcceptInvitation or PartyMutationKindV1.DeclineInvitation =>
                PartyId is null && TargetCharacterId is null && InvitationId is not null,
            PartyMutationKindV1.Leave or PartyMutationKindV1.Disband =>
                PartyId is not null && TargetCharacterId is null && InvitationId is null,
            PartyMutationKindV1.RemoveMember or PartyMutationKindV1.TransferLeadership =>
                PartyId is not null && TargetCharacterId is not null && TargetCharacterId != ActorCharacterId && InvitationId is null,
            _ => false
        };
    }
}

[MessagePackObject]
public sealed record PartyMutationResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public PartyMutationStatusV1 Status { get; init; }
    [Key(4)] public Guid? PartyId { get; init; }
    [Key(5)] public long Revision { get; init; }
    [Key(6)] public Guid? InvitationId { get; init; }
    [Key(7)] public string ReasonCode { get; init; } = "";

    public bool IsValidFor(PartyMutationRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && OperationId == request.OperationId &&
        Enum.IsDefined(Status) && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Status is PartyMutationStatusV1.Applied or PartyMutationStatusV1.Duplicate
            ? PartyId is not null && PartyId != Guid.Empty && Revision > 0 &&
              (Status == PartyMutationStatusV1.Applied ? ReasonCode == "applied" : ReasonCode == "duplicate") &&
              (request.Mutation == PartyMutationKindV1.InviteCharacter
                  ? InvitationId is not null && InvitationId != Guid.Empty : InvitationId is null)
            : PartyId is null && Revision == 0 && InvitationId is null && ReasonCode is not "applied" and not "duplicate");
}

[MessagePackObject]
public sealed record PartyMembershipSummaryV1
{
    [Key(0)] public Guid PartyId { get; init; }
    [Key(1)] public long LeaderCharacterId { get; init; }
    [Key(2)] public long Revision { get; init; }
    [Key(3)] public int MemberCount { get; init; }

    public bool IsValid() => PartyId != Guid.Empty && LeaderCharacterId > 0 && Revision > 0 &&
        MemberCount is > 0 and <= PartyContractValidation.MaximumMembers;
}

[MessagePackObject]
public sealed record PartyMemberSummaryV1
{
    [Key(0)] public long CharacterId { get; init; }
    [Key(1)] public string Name { get; init; } = "";
    [Key(2)] public bool IsLeader { get; init; }
    [Key(3)] public DateTime JoinedAtUtc { get; init; }

    public bool IsValid() => CharacterId > 0 && SocialContractValidation.ValidDisplayName(Name, 96) &&
        JoinedAtUtc.Kind == DateTimeKind.Utc;
}

[MessagePackObject]
public sealed record PartyInvitationSummaryV1
{
    [Key(0)] public Guid InvitationId { get; init; }
    [Key(1)] public Guid PartyId { get; init; }
    [Key(2)] public long OtherCharacterId { get; init; }
    [Key(3)] public string OtherCharacterName { get; init; } = "";
    [Key(4)] public DateTime ExpiresAtUtc { get; init; }
    [Key(5)] public bool IsIncoming { get; init; }

    public bool IsValid() => InvitationId != Guid.Empty && PartyId != Guid.Empty && OtherCharacterId > 0 &&
        SocialContractValidation.ValidDisplayName(OtherCharacterName, 96) && ExpiresAtUtc.Kind == DateTimeKind.Utc;
}
