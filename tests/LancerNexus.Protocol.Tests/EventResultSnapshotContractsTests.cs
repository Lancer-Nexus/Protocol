using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class EventResultSnapshotContractsTests
{
    [Fact]
    public void ClosedEventResultSnapshotRoundTripsAndRequiresConsistentAssignmentMetadata()
    {
        var snapshot = new EventResultSnapshotV1
        {
            EventId = "battle-01",
            ResultId = Guid.NewGuid(),
            AssignmentRevision = 3,
            EventRevision = 8,
            ReservationId = Guid.NewGuid(),
            InstanceId = "event-01",
            AcceptedAtUtc = DateTimeOffset.Parse("2026-10-30T15:00:00Z"),
            Participants =
            [
                new EventParticipantResultV1
                {
                    AccountId = Guid.NewGuid(), CharacterId = 10, Placement = 1, EventPoints = 120,
                    Eliminations = 4, Deaths = 1, ObjectivesCompleted = 2
                }
            ]
        };

        Assert.True(snapshot.IsValid());
        var decoded = MessagePackSerializer.Deserialize<EventResultSnapshotV1>(
            MessagePackSerializer.Serialize(snapshot));
        Assert.Equal(snapshot with { Participants = [] }, decoded with { Participants = [] });
        Assert.Equal(snapshot.Participants, decoded.Participants);
        Assert.False((snapshot with { EventRevision = snapshot.AssignmentRevision - 1 }).IsValid());
    }
}
