using MessagePack;

namespace LancerNexus.Protocol;

public enum SocialMutationStatusV1 : byte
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

public enum GuildRoleV1 : byte
{
    Member = 1,
    Officer = 2,
    Leader = 3
}

public enum GuildMutationKindV1 : byte
{
    InviteCharacter = 1,
    AcceptInvitation = 2,
    DeclineInvitation = 3,
    Leave = 4,
    RemoveMember = 5,
    SetMemberRole = 6,
    TransferLeadership = 7,
    Disband = 8
}

public enum AllianceMutationKindV1 : byte
{
    InviteGuild = 1,
    AcceptInvitation = 2,
    DeclineInvitation = 3,
    Leave = 4,
    RemoveGuild = 5,
    TransferLeadership = 6,
    Disband = 7
}

public static class SocialContractValidation
{
    public const int MaximumIdempotencyKeyLength = 128;
    public const int MaximumGuildNameLength = 48;
    public const int MaximumGuildTagLength = 5;
    public const int MaximumAllianceNameLength = 64;

    public static bool ValidIdempotencyKey(string? value) =>
        value is { Length: > 0 and <= MaximumIdempotencyKeyLength } &&
        value == value.Trim() && !value.Any(char.IsControl);

    public static bool ValidDisplayName(string? value, int maximumLength) =>
        value is { Length: >= 3 } && value.Length <= maximumLength &&
        value == value.Trim() && !value.Any(char.IsControl) && value.Any(character => !char.IsWhiteSpace(character));

    public static bool ValidGuildTag(string? value) =>
        value is { Length: >= 2 and <= MaximumGuildTagLength } &&
        value.All(character => character is >= 'A' and <= 'Z' or >= '0' and <= '9');
}

/// <summary>Creates a guild for the selected character. The Gateway derives account/session authority.</summary>
[MessagePackObject]
public sealed record GuildCreateRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public Guid AccountId { get; init; }
    [Key(4)] public Guid SessionId { get; init; }
    [Key(5)] public long FounderCharacterId { get; init; }
    [Key(6)] public string Name { get; init; } = "";
    [Key(7)] public string Tag { get; init; } = "";
    [Key(8)] public string IdempotencyKey { get; init; } = "";

    public bool IsValid() => SchemaVersion == 1 && CorrelationId != Guid.Empty && OperationId != Guid.Empty &&
        AccountId != Guid.Empty && SessionId != Guid.Empty && FounderCharacterId > 0 &&
        SocialContractValidation.ValidDisplayName(Name, SocialContractValidation.MaximumGuildNameLength) &&
        SocialContractValidation.ValidGuildTag(Tag) && SocialContractValidation.ValidIdempotencyKey(IdempotencyKey);
}

[MessagePackObject]
public sealed record GuildCreateResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public SocialMutationStatusV1 Status { get; init; }
    [Key(4)] public Guid? GuildId { get; init; }
    [Key(5)] public long Revision { get; init; }
    [Key(6)] public string ReasonCode { get; init; } = "";

    public bool IsValidFor(GuildCreateRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && OperationId == request.OperationId &&
        Enum.IsDefined(Status) && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Status is SocialMutationStatusV1.Applied or SocialMutationStatusV1.Duplicate
            ? GuildId is not null && GuildId != Guid.Empty && Revision > 0 &&
              (Status == SocialMutationStatusV1.Applied ? ReasonCode == "created" : ReasonCode == "duplicate")
            : GuildId is null && Revision == 0 && ReasonCode != "created" && ReasonCode != "duplicate");
}

/// <summary>
/// Performs one idempotent guild mutation. For retries, resend the same operation ID and exact payload;
/// reuse of an operation ID with different content must be rejected as a conflict.
/// </summary>
[MessagePackObject]
public sealed record GuildMutationRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public Guid AccountId { get; init; }
    [Key(4)] public Guid SessionId { get; init; }
    [Key(5)] public long ActorCharacterId { get; init; }
    [Key(6)] public Guid? GuildId { get; init; }
    [Key(7)] public GuildMutationKindV1 Mutation { get; init; }
    [Key(8)] public long? TargetCharacterId { get; init; }
    [Key(9)] public Guid? InvitationId { get; init; }
    [Key(10)] public GuildRoleV1? TargetRole { get; init; }
    [Key(11)] public string IdempotencyKey { get; init; } = "";

    public bool IsValid()
    {
        if (SchemaVersion != 1 || CorrelationId == Guid.Empty || OperationId == Guid.Empty ||
            AccountId == Guid.Empty || SessionId == Guid.Empty || ActorCharacterId <= 0 ||
            !Enum.IsDefined(Mutation) || GuildId == Guid.Empty || TargetCharacterId is <= 0 ||
            InvitationId == Guid.Empty || TargetRole is { } role && !Enum.IsDefined(role) ||
            !SocialContractValidation.ValidIdempotencyKey(IdempotencyKey))
            return false;

        return Mutation switch
        {
            GuildMutationKindV1.InviteCharacter => GuildId is not null && TargetCharacterId is not null &&
                                                   InvitationId is null && TargetRole is null &&
                                                   TargetCharacterId != ActorCharacterId,
            GuildMutationKindV1.AcceptInvitation or GuildMutationKindV1.DeclineInvitation => GuildId is null &&
                TargetCharacterId is null && InvitationId is not null && TargetRole is null,
            GuildMutationKindV1.Leave or GuildMutationKindV1.Disband => GuildId is not null &&
                TargetCharacterId is null && InvitationId is null && TargetRole is null,
            GuildMutationKindV1.RemoveMember or GuildMutationKindV1.TransferLeadership => GuildId is not null &&
                TargetCharacterId is not null && InvitationId is null && TargetRole is null &&
                TargetCharacterId != ActorCharacterId,
            GuildMutationKindV1.SetMemberRole => GuildId is not null && TargetCharacterId is not null &&
                InvitationId is null && TargetRole is GuildRoleV1.Member or GuildRoleV1.Officer &&
                TargetCharacterId != ActorCharacterId,
            _ => false
        };
    }
}

[MessagePackObject]
public sealed record GuildMutationResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public SocialMutationStatusV1 Status { get; init; }
    [Key(4)] public long Revision { get; init; }
    [Key(5)] public Guid? InvitationId { get; init; }
    [Key(6)] public string ReasonCode { get; init; } = "";

    public bool IsValidFor(GuildMutationRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && OperationId == request.OperationId &&
        Enum.IsDefined(Status) && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Status is SocialMutationStatusV1.Applied or SocialMutationStatusV1.Duplicate
            ? Revision > 0 && (Status == SocialMutationStatusV1.Applied
                ? ReasonCode == "applied" : ReasonCode == "duplicate") &&
              (request.Mutation == GuildMutationKindV1.InviteCharacter
                  ? InvitationId is not null && InvitationId != Guid.Empty
                  : InvitationId is null)
            : Revision == 0 && InvitationId is null && ReasonCode is not "applied" and not "duplicate");
}

/// <summary>Creates an alliance for the caller's guild. One guild may belong to at most one alliance.</summary>
[MessagePackObject]
public sealed record AllianceCreateRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public Guid AccountId { get; init; }
    [Key(4)] public Guid SessionId { get; init; }
    [Key(5)] public long ActorCharacterId { get; init; }
    [Key(6)] public Guid GuildId { get; init; }
    [Key(7)] public string Name { get; init; } = "";
    [Key(8)] public string IdempotencyKey { get; init; } = "";

    public bool IsValid() => SchemaVersion == 1 && CorrelationId != Guid.Empty && OperationId != Guid.Empty &&
        AccountId != Guid.Empty && SessionId != Guid.Empty && ActorCharacterId > 0 && GuildId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(Name, SocialContractValidation.MaximumAllianceNameLength) &&
        SocialContractValidation.ValidIdempotencyKey(IdempotencyKey);
}

[MessagePackObject]
public sealed record AllianceCreateResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public SocialMutationStatusV1 Status { get; init; }
    [Key(4)] public Guid? AllianceId { get; init; }
    [Key(5)] public long Revision { get; init; }
    [Key(6)] public string ReasonCode { get; init; } = "";

    public bool IsValidFor(AllianceCreateRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && OperationId == request.OperationId &&
        Enum.IsDefined(Status) && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Status is SocialMutationStatusV1.Applied or SocialMutationStatusV1.Duplicate
            ? AllianceId is not null && AllianceId != Guid.Empty && Revision > 0 &&
              (Status == SocialMutationStatusV1.Applied ? ReasonCode == "created" : ReasonCode == "duplicate")
            : AllianceId is null && Revision == 0 && ReasonCode != "created" && ReasonCode != "duplicate");
}

/// <summary>
/// Mutates alliance membership. The actor must be authorized through the selected character's guild;
/// client-supplied guild and alliance IDs are selectors, never proof of membership or authority.
/// </summary>
[MessagePackObject]
public sealed record AllianceMutationRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public Guid AccountId { get; init; }
    [Key(4)] public Guid SessionId { get; init; }
    [Key(5)] public long ActorCharacterId { get; init; }
    [Key(6)] public Guid ActorGuildId { get; init; }
    [Key(7)] public Guid? AllianceId { get; init; }
    [Key(8)] public AllianceMutationKindV1 Mutation { get; init; }
    [Key(9)] public Guid? TargetGuildId { get; init; }
    [Key(10)] public Guid? InvitationId { get; init; }
    [Key(11)] public string IdempotencyKey { get; init; } = "";

    public bool IsValid()
    {
        if (SchemaVersion != 1 || CorrelationId == Guid.Empty || OperationId == Guid.Empty ||
            AccountId == Guid.Empty || SessionId == Guid.Empty || ActorCharacterId <= 0 || ActorGuildId == Guid.Empty ||
            AllianceId == Guid.Empty || !Enum.IsDefined(Mutation) || TargetGuildId == Guid.Empty ||
            InvitationId == Guid.Empty || TargetGuildId == ActorGuildId ||
            !SocialContractValidation.ValidIdempotencyKey(IdempotencyKey))
            return false;

        return Mutation switch
        {
            AllianceMutationKindV1.InviteGuild or AllianceMutationKindV1.RemoveGuild or
                AllianceMutationKindV1.TransferLeadership => AllianceId is not null && TargetGuildId is not null &&
                                                             InvitationId is null,
            AllianceMutationKindV1.AcceptInvitation or AllianceMutationKindV1.DeclineInvitation =>
                AllianceId is null && TargetGuildId is null && InvitationId is not null,
            AllianceMutationKindV1.Leave or AllianceMutationKindV1.Disband => AllianceId is not null &&
                TargetGuildId is null && InvitationId is null,
            _ => false
        };
    }
}

[MessagePackObject]
public sealed record AllianceMutationResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public SocialMutationStatusV1 Status { get; init; }
    [Key(4)] public long Revision { get; init; }
    [Key(5)] public Guid? InvitationId { get; init; }
    [Key(6)] public string ReasonCode { get; init; } = "";

    public bool IsValidFor(AllianceMutationRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && OperationId == request.OperationId &&
        Enum.IsDefined(Status) && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Status is SocialMutationStatusV1.Applied or SocialMutationStatusV1.Duplicate
            ? Revision > 0 && (Status == SocialMutationStatusV1.Applied
                ? ReasonCode == "applied" : ReasonCode == "duplicate") &&
              (request.Mutation == AllianceMutationKindV1.InviteGuild
                  ? InvitationId is not null && InvitationId != Guid.Empty
                  : InvitationId is null)
            : Revision == 0 && InvitationId is null && ReasonCode is not "applied" and not "duplicate");
}

/// <summary>One character's current guild and optional alliance context for client channel availability.</summary>
[MessagePackObject]
public sealed record SocialMembershipReadRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid AccountId { get; init; }
    [Key(3)] public Guid SessionId { get; init; }
    [Key(4)] public long CharacterId { get; init; }

    public bool IsValid() => SchemaVersion == 1 && CorrelationId != Guid.Empty && AccountId != Guid.Empty &&
        SessionId != Guid.Empty && CharacterId > 0;
}

[MessagePackObject]
public sealed record GuildMembershipSummaryV1
{
    [Key(0)] public Guid GuildId { get; init; }
    [Key(1)] public string Name { get; init; } = "";
    [Key(2)] public string Tag { get; init; } = "";
    [Key(3)] public GuildRoleV1 Role { get; init; }
    [Key(4)] public long Revision { get; init; }

    public bool IsValid() => GuildId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(Name, SocialContractValidation.MaximumGuildNameLength) &&
        SocialContractValidation.ValidGuildTag(Tag) && Enum.IsDefined(Role) && Revision > 0;
}

[MessagePackObject]
public sealed record AllianceMembershipSummaryV1
{
    [Key(0)] public Guid AllianceId { get; init; }
    [Key(1)] public string Name { get; init; } = "";
    [Key(2)] public long Revision { get; init; }

    public bool IsValid() => AllianceId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(Name, SocialContractValidation.MaximumAllianceNameLength) &&
        Revision > 0;
}

[MessagePackObject]
public sealed record GuildMemberSummaryV1
{
    [Key(0)] public long CharacterId { get; init; }
    [Key(1)] public string Name { get; init; } = "";
    [Key(2)] public GuildRoleV1 Role { get; init; }

    public bool IsValid() => CharacterId > 0 && SocialContractValidation.ValidDisplayName(Name, 96) && Enum.IsDefined(Role);
}

[MessagePackObject]
public sealed record GuildInvitationSummaryV1
{
    [Key(0)] public Guid InvitationId { get; init; }
    [Key(1)] public Guid GuildId { get; init; }
    [Key(2)] public string GuildName { get; init; } = "";
    [Key(3)] public long OtherCharacterId { get; init; }
    [Key(4)] public string OtherCharacterName { get; init; } = "";
    [Key(5)] public DateTime ExpiresAtUtc { get; init; }
    [Key(6)] public bool IsIncoming { get; init; }

    public bool IsValid() => InvitationId != Guid.Empty && GuildId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(GuildName, SocialContractValidation.MaximumGuildNameLength) &&
        OtherCharacterId > 0 && SocialContractValidation.ValidDisplayName(OtherCharacterName, 96) &&
        ExpiresAtUtc.Kind == DateTimeKind.Utc;
}

[MessagePackObject]
public sealed record AllianceGuildSummaryV1
{
    [Key(0)] public Guid GuildId { get; init; }
    [Key(1)] public string Name { get; init; } = "";
    [Key(2)] public string Tag { get; init; } = "";
    [Key(3)] public int MemberCount { get; init; }
    [Key(4)] public bool IsLeader { get; init; }

    public bool IsValid() => GuildId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(Name, SocialContractValidation.MaximumGuildNameLength) &&
        SocialContractValidation.ValidGuildTag(Tag) && MemberCount > 0;
}

[MessagePackObject]
public sealed record AllianceInvitationSummaryV1
{
    [Key(0)] public Guid InvitationId { get; init; }
    [Key(1)] public Guid AllianceId { get; init; }
    [Key(2)] public string AllianceName { get; init; } = "";
    [Key(3)] public Guid OtherGuildId { get; init; }
    [Key(4)] public string OtherGuildName { get; init; } = "";
    [Key(5)] public DateTime ExpiresAtUtc { get; init; }
    [Key(6)] public bool IsIncoming { get; init; }

    public bool IsValid() => InvitationId != Guid.Empty && AllianceId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(AllianceName, SocialContractValidation.MaximumAllianceNameLength) &&
        OtherGuildId != Guid.Empty &&
        SocialContractValidation.ValidDisplayName(OtherGuildName, SocialContractValidation.MaximumGuildNameLength) &&
        ExpiresAtUtc.Kind == DateTimeKind.Utc;
}

[MessagePackObject]
public sealed record SocialMembershipReadResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public bool Accepted { get; init; }
    [Key(3)] public string ReasonCode { get; init; } = "";
    [Key(4)] public GuildMembershipSummaryV1? Guild { get; init; }
    [Key(5)] public AllianceMembershipSummaryV1? Alliance { get; init; }
    [Key(6)] public GuildMemberSummaryV1[] GuildMembers { get; init; } = [];
    [Key(7)] public GuildInvitationSummaryV1[] GuildInvitations { get; init; } = [];
    [Key(8)] public AllianceGuildSummaryV1[] AllianceGuilds { get; init; } = [];
    [Key(9)] public AllianceInvitationSummaryV1[] AllianceInvitations { get; init; } = [];
    [Key(10)] public PartyMembershipSummaryV1? Party { get; init; }
    [Key(11)] public PartyMemberSummaryV1[] PartyMembers { get; init; } = [];
    [Key(12)] public PartyInvitationSummaryV1[] PartyInvitations { get; init; } = [];

    public bool IsValidFor(SocialMembershipReadRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Accepted
            ? ReasonCode == "read" && (Guild is null || Guild.IsValid()) &&
              (Alliance is null || Alliance.IsValid()) && (Alliance is null || Guild is not null) &&
              GuildMembers is not null && GuildMembers.Length <= 500 && GuildMembers.All(member => member.IsValid()) &&
              GuildInvitations is not null && GuildInvitations.Length <= 200 && GuildInvitations.All(invitation => invitation.IsValid()) &&
              AllianceGuilds is not null && AllianceGuilds.Length <= 100 && AllianceGuilds.All(guild => guild.IsValid()) &&
              AllianceInvitations is not null && AllianceInvitations.Length <= 200 && AllianceInvitations.All(invitation => invitation.IsValid()) &&
              (Party is null || Party.IsValid()) && PartyMembers is not null && PartyMembers.Length <= PartyContractValidation.MaximumMembers &&
              PartyMembers.All(member => member.IsValid()) && PartyInvitations is not null && PartyInvitations.Length <= 100 &&
              PartyInvitations.All(invitation => invitation.IsValid()) &&
              (Party is null
                  ? PartyMembers.Length == 0
                  : PartyMembers.Length == Party.MemberCount &&
                    PartyMembers.Count(member => member.IsLeader) == 1 &&
                    PartyMembers.Any(member => member.IsLeader && member.CharacterId == Party.LeaderCharacterId) &&
                    PartyMembers.Any(member => member.CharacterId == request.CharacterId)) &&
              (Guild is not null || GuildMembers.Length == 0 && Alliance is null && AllianceGuilds.Length == 0) &&
              (Guild is not null || AllianceInvitations.Length == 0) &&
              (Alliance is not null || AllianceGuilds.Length == 0)
            : ReasonCode is "session_rejected" or "character_not_found" or "unavailable" &&
              Guild is null && Alliance is null && GuildMembers.Length == 0 && GuildInvitations.Length == 0 &&
              AllianceGuilds.Length == 0 && AllianceInvitations.Length == 0 && Party is null &&
              PartyMembers.Length == 0 && PartyInvitations.Length == 0);
}
