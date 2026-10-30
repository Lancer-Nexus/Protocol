using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class EventParticipantStatusContractsTests
{
    [Fact]
    public void StatusReportRoundTripsAndRejectsDuplicateOrFinalStatuses()
    {
        var request = new EventParticipantStatusReportRequestV1
        {
            RequestId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid(),
            EventId = "arena-2026",
            EventRevision = 7,
            InstanceId = "event-instance-1",
            Participants =
            [
                new EventParticipantStatusUpdateV1
                {
                    AccountId = Guid.NewGuid(), CharacterId = 501, Status = EventParticipantStatusV1.Present
                }
            ]
        };

        Assert.True(request.IsValid());
        var decoded = MessagePackSerializer.Deserialize<EventParticipantStatusReportRequestV1>(
            MessagePackSerializer.Serialize(request));
        Assert.Equal(request with { Participants = [] }, decoded with { Participants = [] });
        Assert.Equal(request.Participants, decoded.Participants);
        Assert.False((request with
        {
            Participants = [request.Participants[0], request.Participants[0] with { CharacterId = 502 }]
        }).IsValid());
        Assert.False((request with
        {
            Participants = [request.Participants[0] with { Status = EventParticipantStatusV1.NoShow }]
        }).IsValid());
    }

    [Fact]
    public void ParticipantStatusSnapshotRoundTripsAndRequiresUnknownStatusesToHaveNoTimestamp()
    {
        var snapshot = new EventParticipantStatusSnapshotV1
        {
            EventId = "arena-2026",
            EventRevision = 9,
            AssignmentRevision = 4,
            InstanceId = "event-instance-1",
            Participants =
            [
                new EventParticipantStatusSnapshotEntryV1
                {
                    AccountId = Guid.NewGuid(), CharacterId = 501, Status = EventParticipantStatusV1.Present,
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                },
                new EventParticipantStatusSnapshotEntryV1
                {
                    AccountId = Guid.NewGuid(), CharacterId = 502, Status = null, UpdatedAtUtc = null
                }
            ]
        };
        var decision = new EventParticipantStatusSnapshotDecisionV1
        {
            Status = EventParticipantStatusSnapshotStatusV1.Available,
            Snapshot = snapshot
        };

        Assert.True(decision.IsValid());
        var decoded = MessagePackSerializer.Deserialize<EventParticipantStatusSnapshotDecisionV1>(
            MessagePackSerializer.Serialize(decision));
        Assert.Equal(decision with { Snapshot = null }, decoded with { Snapshot = null });
        Assert.Equal(snapshot.EventId, decoded.Snapshot!.EventId);
        Assert.Equal(snapshot.Participants.Length, decoded.Snapshot.Participants.Length);
        Assert.Equal(snapshot.Participants[0], decoded.Snapshot.Participants[0]);
        Assert.Equal(snapshot.Participants[1], decoded.Snapshot.Participants[1]);
        Assert.False((snapshot with
        {
            Participants = [snapshot.Participants[1] with { UpdatedAtUtc = DateTimeOffset.UtcNow }]
        }).IsValid());
        Assert.False((decision with { Snapshot = null }).IsValid());
    }
}
