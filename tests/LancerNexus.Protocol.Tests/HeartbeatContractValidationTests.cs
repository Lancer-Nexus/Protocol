using LancerNexus.Protocol;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class HeartbeatContractValidationTests
{
    [Fact]
    public void ValidHeartbeatsPassStructuralValidationWithoutChangingWireShape()
    {
        var agent = new AgentHeartbeat
        {
            AgentId = "agent-1", NodeId = "node-1", BuildVersion = "build-1", Sequence = 1,
            Capabilities = ["cluster_handshake_v1", "agent_heartbeat_v1"]
        };
        var instance = new InstanceHeartbeat
        {
            AgentId = agent.AgentId, InstanceId = "li-01", SystemId = "li01", Sequence = 1,
            CurrentPlayers = 2, MaxPlayers = 200, Endpoint = "quic://li01:7443",
            Capabilities = ["instance_heartbeat_v1"], SystemIds = ["li01", "li03"]
        };

        Assert.True(agent.IsValid());
        Assert.True(instance.IsValid());
        Assert.Equal(6, MessagePack.MessagePackSerializer.Serialize(agent).AsSpan()[0] & 0x0F);
        Assert.Equal(12, MessagePack.MessagePackSerializer.Serialize(instance).AsSpan()[0] & 0x0F);
    }

    [Fact]
    public void AgentHeartbeatRejectsInvalidCapabilitiesAndOversizedIdentity()
    {
        Assert.False(Agent(["", "valid"]).IsValid());
        Assert.False(Agent(Enumerable.Repeat("capability", 33).ToArray()).IsValid());
        Assert.False(Agent([new string('c', 97)]).IsValid());
        Assert.False(Agent(nodeId: new string('n', 129)).IsValid());
        Assert.False(Agent(sequence: 0).IsValid());
    }

    [Fact]
    public void InstanceHeartbeatRejectsInvalidCapacitySystemsAndCapabilities()
    {
        Assert.False(Instance(currentPlayers: -1).IsValid());
        Assert.False(Instance(currentPlayers: 201).IsValid());
        Assert.False(Instance(maxPlayers: 0).IsValid());
        Assert.False(Instance(systemIds: ["li01", "LI01"]).IsValid());
        Assert.False(Instance(systemIds: ["li02"]).IsValid());
        Assert.False(Instance(capabilities: ["duplicate", "duplicate"]).IsValid());
        Assert.False(Instance(endpoint: new string('e', 513)).IsValid());
    }

    private static AgentHeartbeat Agent(string[]? capabilities = null, string nodeId = "node", ulong sequence = 1) => new()
    {
        AgentId = "agent", NodeId = nodeId, BuildVersion = "build", Sequence = sequence,
        Capabilities = capabilities ?? []
    };

    private static InstanceHeartbeat Instance(int currentPlayers = 0, int maxPlayers = 200,
        string[]? systemIds = null, string[]? capabilities = null, string endpoint = "quic://li01:7443") => new()
    {
        AgentId = "agent", InstanceId = "li-01", SystemId = "li01", Sequence = 1,
        CurrentPlayers = currentPlayers, MaxPlayers = maxPlayers, Endpoint = endpoint,
        SystemIds = systemIds ?? [], Capabilities = capabilities ?? []
    };
}
