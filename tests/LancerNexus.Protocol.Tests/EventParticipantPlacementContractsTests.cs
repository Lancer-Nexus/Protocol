using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class EventParticipantPlacementContractsTests
{
    [Fact]
    public void PlacementRequestBindsGatewayIdentityLeaseAndSource()
    {
        var request = new EventParticipantPlacementRequestV1
        {
            RequestId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid(),
            EventId = "arena-2026",
            AccountId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            CharacterId = 501,
            LeaseVersion = 7,
            CurrentInstanceId = "li-01"
        };

        Assert.True(request.IsValid());
        var bytes = MessagePackSerializer.Serialize(request);
        Assert.Equal(9, new MessagePackReader(bytes).ReadArrayHeader());
        Assert.Equal(request, MessagePackSerializer.Deserialize<EventParticipantPlacementRequestV1>(bytes));
        Assert.False((request with { LeaseVersion = 0 }).IsValid());
        Assert.False((request with { CurrentInstanceId = "li 01" }).IsValid());
    }

    [Fact]
    public void PlacementDecisionRequiresACompleteFencedAssignmentOrAnEmptyFailure()
    {
        var decision = new EventParticipantPlacementDecisionV1
        {
            RequestId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid(),
            Status = EventParticipantPlacementStatusV1.Assigned,
            LeaseVersion = 7,
            RegistrationId = Guid.NewGuid(),
            EventRevision = 12,
            Phase = NexusEventPhase.Locked,
            AssignmentRevision = 10,
            ReservationId = Guid.NewGuid(),
            InstanceId = "li-event-01",
            SystemId = "li01",
            Endpoint = "127.0.0.1:26008",
            StartsUtc = DateTimeOffset.Parse("2026-10-31T13:00:00Z"),
            EndsUtc = DateTimeOffset.Parse("2026-10-31T15:00:00Z")
        };

        Assert.True(decision.IsValid());
        var bytes = MessagePackSerializer.Serialize(decision);
        Assert.Equal(16, new MessagePackReader(bytes).ReadArrayHeader());
        Assert.Equal(decision, MessagePackSerializer.Deserialize<EventParticipantPlacementDecisionV1>(bytes));
        Assert.False((decision with { Phase = NexusEventPhase.ResultExport }).IsValid());
        Assert.False((decision with { AssignmentRevision = decision.EventRevision + 1 }).IsValid());
        Assert.False((decision with { Endpoint = "127.0.0.1:26008\nforged" }).IsValid());
        Assert.False((decision with { EndsUtc = decision.StartsUtc }).IsValid());

        var rejected = decision with
        {
            Status = EventParticipantPlacementStatusV1.NotRegistered,
            RegistrationId = null,
            EventRevision = null,
            Phase = null,
            AssignmentRevision = null,
            ReservationId = null,
            InstanceId = null,
            SystemId = null,
            Endpoint = null,
            StartsUtc = null,
            EndsUtc = null,
            ErrorCode = "participant_not_registered"
        };
        Assert.True(rejected.IsValid());
        Assert.False((rejected with { InstanceId = "li-event-01" }).IsValid());
        Assert.False((rejected with { ErrorCode = null }).IsValid());
    }
}
