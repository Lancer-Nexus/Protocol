using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class TransferRequestValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TransferPrepareValidationAcceptsPlacementBySystemAndKeepsWireKeys()
    {
        var request = Prepare();

        Assert.True(request.IsValid(Now));
        Assert.True(request.IsStructurallyValid());
        Assert.Equal(9, new MessagePackReader(MessagePackSerializer.Serialize(request)).ReadArrayHeader());
    }

    [Fact]
    public void TransferPrepareValidationRejectsInvalidIdentityFieldsAndBounds()
    {
        Assert.False(Prepare(transferId: Guid.Empty).IsStructurallyValid());
        Assert.False(Prepare(sessionId: Guid.Empty).IsStructurallyValid());
        Assert.False(Prepare(characterId: 0).IsStructurallyValid());
        Assert.False(Prepare(sourceInstanceId: " ").IsStructurallyValid());
        Assert.False(Prepare(targetSystemId: new string('s', 97)).IsStructurallyValid());
        Assert.False(Prepare(groupId: new string('g', 97)).IsStructurallyValid());
        Assert.False(Prepare(idempotencyKey: "bad\nkey").IsStructurallyValid());
    }

    [Fact]
    public void TransferPrepareValidationBoundsExpiryAndRequiresUtc()
    {
        Assert.False((Prepare(expiry: Now.AddSeconds(-1).UtcDateTime)).IsValid(Now));
        Assert.False((Prepare(expiry: Now.AddMinutes(2).AddTicks(1).UtcDateTime)).IsValid(Now));
        Assert.False((Prepare(expiry: DateTime.SpecifyKind(Now.AddSeconds(30).DateTime, DateTimeKind.Local))).IsValid(Now));
    }

    [Fact]
    public void TransferStartValidationAllowsGatewayDerivedAccountButChecksRequestShape()
    {
        var request = Start();

        Assert.True(request.IsValid(Now));
        Assert.False(Start(characterId: -1).IsStructurallyValid());
        Assert.False(Start(targetSystemId: "\t").IsStructurallyValid());
        Assert.False(Start(idempotencyKey: new string('i', 129)).IsStructurallyValid());
        Assert.False(Start(transferId: Guid.Empty).IsStructurallyValid());
        Assert.False(Start(expiry: Now.AddSeconds(-1).UtcDateTime).IsValid(Now));
        Assert.False(Start(expiry: Now.AddMinutes(2).AddTicks(1).UtcDateTime).IsValid(Now));
        Assert.False(Start(expiry: DateTime.SpecifyKind(Now.AddSeconds(30).DateTime, DateTimeKind.Local)).IsValid(Now));
        Assert.Equal(9, new MessagePackReader(MessagePackSerializer.Serialize(request)).ReadArrayHeader());
    }

    private static TransferPrepareRequest Prepare(Guid? transferId = null, Guid? sessionId = null,
        long characterId = 42, string sourceInstanceId = "li01-instance", string targetSystemId = "li03",
        string? groupId = null, string idempotencyKey = "transfer-42", DateTime? expiry = null) => new()
    {
        TransferId = transferId ?? Guid.NewGuid(), SessionId = sessionId ?? Guid.NewGuid(), CharacterId = characterId,
        SourceInstanceId = sourceInstanceId, TargetInstanceId = "", TargetSystemId = targetSystemId,
        GroupId = groupId, ExpiresUtc = expiry ?? Now.AddSeconds(30).UtcDateTime,
        IdempotencyKey = idempotencyKey
    };

    private static TransferStartRequest Start(Guid? transferId = null, long characterId = 42,
        string targetSystemId = "li03", string idempotencyKey = "transfer-42", DateTime? expiry = null) => new()
    {
        TransferId = transferId ?? Guid.NewGuid(), SessionId = Guid.NewGuid(), CharacterId = characterId,
        TargetInstanceId = "", TargetSystemId = targetSystemId, ExpiresUtc = expiry ?? Now.AddSeconds(30).UtcDateTime,
        IdempotencyKey = idempotencyKey
    };
}
