using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class PartyContractsTests
{
    private static readonly MessagePackSerializerOptions Untrusted =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);

    [Fact]
    public void PartyMutationValuesAndAppendOnlyWireShapeAreStable()
    {
        Assert.Equal((byte)1, (byte)PartyMutationKindV1.Create);
        Assert.Equal((byte)8, (byte)PartyMutationKindV1.Disband);
        Assert.Equal((byte)8, PartyContractValidation.MaximumMembers);

        var request = Request(PartyMutationKindV1.Create);
        var payload = MessagePackSerializer.Serialize(request);
        var reader = new MessagePackReader(payload);
        Assert.Equal(11, reader.ReadArrayHeader());
        Assert.Equal(1, reader.ReadInt32());
        Assert.Equal(request, MessagePackSerializer.Deserialize<PartyMutationRequestV1>(payload, Untrusted));
    }

    [Fact]
    public void PartyMutationShapesRequireOnlyTheFieldsForTheirAction()
    {
        Assert.True(Request(PartyMutationKindV1.Create).IsValid());
        Assert.False((Request(PartyMutationKindV1.Create) with { PartyId = Guid.NewGuid() }).IsValid());
        Assert.False((Request(PartyMutationKindV1.Create) with { TargetCharacterId = 99 }).IsValid());
        Assert.True((Request(PartyMutationKindV1.InviteCharacter) with
            { PartyId = Guid.NewGuid(), TargetCharacterId = 99 }).IsValid());
        Assert.False((Request(PartyMutationKindV1.InviteCharacter) with
            { PartyId = Guid.NewGuid(), TargetCharacterId = 42 }).IsValid());
        Assert.True((Request(PartyMutationKindV1.AcceptInvitation) with { InvitationId = Guid.NewGuid() }).IsValid());
        Assert.False((Request(PartyMutationKindV1.AcceptInvitation) with
            { InvitationId = Guid.NewGuid(), PartyId = Guid.NewGuid() }).IsValid());
    }

    [Fact]
    public void PartyMutationResultBindsOperationAndInviteIdToTheRequest()
    {
        var request = Request(PartyMutationKindV1.InviteCharacter) with
            { PartyId = Guid.NewGuid(), TargetCharacterId = 99 };
        var result = new PartyMutationResultV1
        {
            CorrelationId = request.CorrelationId, OperationId = request.OperationId,
            Status = PartyMutationStatusV1.Applied, PartyId = request.PartyId,
            Revision = 2, InvitationId = Guid.NewGuid(), ReasonCode = "applied"
        };
        Assert.True(result.IsValidFor(request));
        Assert.False((result with { OperationId = Guid.NewGuid() }).IsValidFor(request));
        Assert.False((result with { InvitationId = null }).IsValidFor(request));
        Assert.False((result with { PartyId = Guid.Empty }).IsValidFor(request));
    }

    [Fact]
    public void PartyMembershipMustMatchTheLeaseCharacterAndLeaderRoster()
    {
        var request = new SocialMembershipReadRequestV1
        {
            CorrelationId = Guid.NewGuid(), AccountId = Guid.NewGuid(), SessionId = Guid.NewGuid(), CharacterId = 42
        };
        var partyId = Guid.NewGuid();
        var result = new SocialMembershipReadResultV1
        {
            CorrelationId = request.CorrelationId, Accepted = true, ReasonCode = "read",
            Party = new PartyMembershipSummaryV1 { PartyId = partyId, LeaderCharacterId = 42, Revision = 3, MemberCount = 2 },
            PartyMembers = [
                new PartyMemberSummaryV1 { CharacterId = 42, Name = "Pilot", IsLeader = true, JoinedAtUtc = DateTime.UtcNow },
                new PartyMemberSummaryV1 { CharacterId = 99, Name = "Wingmate", JoinedAtUtc = DateTime.UtcNow }
            ]
        };
        Assert.True(result.IsValidFor(request));
        Assert.False((result with { PartyMembers = result.PartyMembers[..1] }).IsValidFor(request));
        Assert.False((result with { PartyMembers = [result.PartyMembers[0], result.PartyMembers[1] with { IsLeader = true }] }).IsValidFor(request));
        Assert.False((result with { PartyMembers = [result.PartyMembers[1], result.PartyMembers[0] with { CharacterId = 7 }] }).IsValidFor(request));
    }

    private static PartyMutationRequestV1 Request(PartyMutationKindV1 mutation) => new()
    {
        CorrelationId = Guid.NewGuid(), OperationId = Guid.NewGuid(), AccountId = Guid.NewGuid(),
        SessionId = Guid.NewGuid(), ActorCharacterId = 42, Mutation = mutation,
        IdempotencyKey = Guid.NewGuid().ToString("N")
    };
}
