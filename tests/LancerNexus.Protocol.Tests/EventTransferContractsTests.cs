using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class EventTransferContractsTests
{
    [Fact]
    public void EventTransferPrepareCarriesNormalTransferAndDurableAssignmentFence()
    {
        var transfer = new TransferPrepareRequest
        {
            TransferId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            CharacterId = 501,
            SourceInstanceId = "li-01",
            TargetInstanceId = "event-li-01",
            TargetSystemId = "li01",
            ExpiresUtc = DateTime.UtcNow.AddMinutes(1),
            IdempotencyKey = "event-transfer-1"
        };
        var request = new EventTransferPrepareRequestV1
        {
            Transfer = transfer,
            Binding = new EventTransferBindingV1
            {
                EventId = "arena-2026",
                ReservationId = Guid.NewGuid(),
                AssignmentRevision = 12
            }
        };

        Assert.True(request.IsValid());
        var bytes = MessagePackSerializer.Serialize(request);
        Assert.Equal(3, new MessagePackReader(bytes).ReadArrayHeader());
        var copy = MessagePackSerializer.Deserialize<EventTransferPrepareRequestV1>(bytes);
        Assert.Equal(request.SchemaVersion, copy.SchemaVersion);
        Assert.Equal(request.Binding.EventId, copy.Binding.EventId);
        Assert.Equal(request.Binding.ReservationId, copy.Binding.ReservationId);
        Assert.Equal(request.Binding.AssignmentRevision, copy.Binding.AssignmentRevision);
        Assert.Equal(transfer.TransferId, copy.Transfer.TransferId);
        Assert.False((request with { Binding = request.Binding with { ReservationId = Guid.Empty } }).IsValid());
        Assert.False((request with { Binding = request.Binding with { AssignmentRevision = 0 } }).IsValid());
        Assert.False((request with { Binding = request.Binding with { EventId = "arena 2026" } }).IsValid());
        Assert.False((request with { Transfer = new TransferPrepareRequest() }).IsValid());
    }
}
