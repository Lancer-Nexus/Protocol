using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class SocialContractsTests
{
    private static readonly MessagePackSerializerOptions Untrusted =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);

    [Fact]
    public void GuildAndAllianceEnumsKeepStableWireValues()
    {
        Assert.Equal((byte)1, (byte)GuildRoleV1.Member);
        Assert.Equal((byte)2, (byte)GuildRoleV1.Officer);
        Assert.Equal((byte)3, (byte)GuildRoleV1.Leader);
        Assert.Equal((byte)1, (byte)GuildMutationKindV1.InviteCharacter);
        Assert.Equal((byte)8, (byte)GuildMutationKindV1.Disband);
        Assert.Equal((byte)1, (byte)AllianceMutationKindV1.InviteGuild);
        Assert.Equal((byte)7, (byte)AllianceMutationKindV1.Disband);
    }

    [Fact]
    public void GuildCreateContractRoundTripsWithFixedArrayKeys()
    {
        var request = new GuildCreateRequestV1
        {
            CorrelationId = Guid.NewGuid(),
            OperationId = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            FounderCharacterId = 41,
            Name = "Liberty Fleet",
            Tag = "LF",
            IdempotencyKey = "create-guild-41"
        };
        var payload = MessagePackSerializer.Serialize(request);
        var reader = new MessagePackReader(payload);

        Assert.True(request.IsValid());
        Assert.Equal(9, reader.ReadArrayHeader());
        Assert.Equal(1, reader.ReadInt32());
        reader.Skip();
        Assert.Equal(request, MessagePackSerializer.Deserialize<GuildCreateRequestV1>(payload, Untrusted));
    }

    [Fact]
    public void GuildMutationRequiresFieldsThatMatchTheChosenOperation()
    {
        var invite = GuildMutation(GuildMutationKindV1.InviteCharacter) with { TargetCharacterId = 84 };
        var accept = GuildMutation(GuildMutationKindV1.AcceptInvitation) with { InvitationId = Guid.NewGuid() };
        var setRole = GuildMutation(GuildMutationKindV1.SetMemberRole) with
        {
            TargetCharacterId = 84,
            TargetRole = GuildRoleV1.Officer
        };

        Assert.True(invite.IsValid());
        Assert.True(accept.IsValid());
        Assert.True(setRole.IsValid());
        Assert.False((invite with { TargetCharacterId = invite.ActorCharacterId }).IsValid());
        Assert.False((accept with { GuildId = Guid.NewGuid() }).IsValid());
        Assert.False((setRole with { TargetRole = GuildRoleV1.Leader }).IsValid());
        Assert.False((setRole with { InvitationId = Guid.NewGuid() }).IsValid());
        Assert.False((invite with { IdempotencyKey = "" }).IsValid());
    }

    [Fact]
    public void GuildAndAllianceMutationIdempotencyKeysAreAppendedWithoutMovingPriorKeys()
    {
        var guild = GuildMutation(GuildMutationKindV1.Leave);
        var guildPayload = MessagePackSerializer.Serialize(guild);
        var guildReader = new MessagePackReader(guildPayload);
        Assert.Equal(12, guildReader.ReadArrayHeader());
        Assert.Equal(1, guildReader.ReadInt32());
        for (var i = 0; i < 10; i++) guildReader.Skip();
        Assert.Equal("guild-op-1", guildReader.ReadString());

        var alliance = AllianceMutation(AllianceMutationKindV1.Leave) with { AllianceId = Guid.NewGuid() };
        var alliancePayload = MessagePackSerializer.Serialize(alliance);
        var allianceReader = new MessagePackReader(alliancePayload);
        Assert.Equal(12, allianceReader.ReadArrayHeader());
        Assert.Equal(1, allianceReader.ReadInt32());
        for (var i = 0; i < 10; i++) allianceReader.Skip();
        Assert.Equal("alliance-op-1", allianceReader.ReadString());
    }

    [Fact]
    public void MembershipRosterAndInvitationFieldsAreAppendOnly()
    {
        var request = new SocialMembershipReadRequestV1
        {
            CorrelationId = Guid.NewGuid(), AccountId = Guid.NewGuid(), SessionId = Guid.NewGuid(), CharacterId = 41
        };
        var response = new SocialMembershipReadResultV1
        {
            CorrelationId = request.CorrelationId, Accepted = true, ReasonCode = "read",
            Guild = new GuildMembershipSummaryV1
            {
                GuildId = Guid.NewGuid(), Name = "Test Guild", Tag = "TG", Role = GuildRoleV1.Leader, Revision = 1
            },
            GuildMembers = [new GuildMemberSummaryV1 { CharacterId = 41, Name = "Pilot One", Role = GuildRoleV1.Leader }]
        };
        var payload = MessagePackSerializer.Serialize(response);
        var reader = new MessagePackReader(payload);
        Assert.Equal(13, reader.ReadArrayHeader());
        Assert.True(response.IsValidFor(request));
        var decoded = MessagePackSerializer.Deserialize<SocialMembershipReadResultV1>(payload, Untrusted);
        Assert.Equal(response.Guild, decoded.Guild);
        Assert.Equal(response.GuildMembers[0], decoded.GuildMembers[0]);
    }

    [Fact]
    public void AllianceMutationBindsAnInviteToOneTargetGuildAndInvitation()
    {
        var invite = AllianceMutation(AllianceMutationKindV1.InviteGuild) with
        {
            AllianceId = Guid.NewGuid(),
            TargetGuildId = Guid.NewGuid()
        };
        var accept = AllianceMutation(AllianceMutationKindV1.AcceptInvitation) with
        {
            InvitationId = Guid.NewGuid()
        };

        Assert.True(invite.IsValid());
        Assert.True(accept.IsValid());
        Assert.False((invite with { TargetGuildId = invite.ActorGuildId }).IsValid());
        Assert.False((accept with { AllianceId = Guid.NewGuid() }).IsValid());
        Assert.False((invite with { InvitationId = Guid.NewGuid() }).IsValid());
        Assert.False((invite with { IdempotencyKey = "" }).IsValid());
    }

    [Fact]
    public void MembershipReadCannotReturnAnAllianceWithoutItsGuild()
    {
        var request = new SocialMembershipReadRequestV1
        {
            CorrelationId = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            CharacterId = 41
        };
        var response = new SocialMembershipReadResultV1
        {
            CorrelationId = request.CorrelationId,
            Accepted = true,
            ReasonCode = "read",
            Alliance = new AllianceMembershipSummaryV1
            {
                AllianceId = Guid.NewGuid(),
                Name = "Outer Rim Compact",
                Revision = 3
            }
        };

        Assert.True(request.IsValid());
        Assert.False(response.IsValidFor(request));
        Assert.True((response with { Alliance = null }).IsValidFor(request));
        Assert.False((response with { CorrelationId = Guid.NewGuid() }).IsValidFor(request));
    }

    private static GuildMutationRequestV1 GuildMutation(GuildMutationKindV1 mutation) => new()
    {
        CorrelationId = Guid.NewGuid(),
        OperationId = Guid.NewGuid(),
        AccountId = Guid.NewGuid(),
        SessionId = Guid.NewGuid(),
        ActorCharacterId = 41,
        GuildId = mutation is GuildMutationKindV1.AcceptInvitation or GuildMutationKindV1.DeclineInvitation
            ? null : Guid.NewGuid(),
        Mutation = mutation,
        IdempotencyKey = "guild-op-1"
    };

    private static AllianceMutationRequestV1 AllianceMutation(AllianceMutationKindV1 mutation) => new()
    {
        CorrelationId = Guid.NewGuid(),
        OperationId = Guid.NewGuid(),
        AccountId = Guid.NewGuid(),
        SessionId = Guid.NewGuid(),
        ActorCharacterId = 41,
        ActorGuildId = Guid.NewGuid(),
        Mutation = mutation,
        IdempotencyKey = "alliance-op-1"
    };
}
