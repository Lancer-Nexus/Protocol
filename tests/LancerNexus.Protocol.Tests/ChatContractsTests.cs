using LancerNexus.Protocol;
using MessagePack;
using Xunit;

namespace LancerNexus.Protocol.Tests;

public sealed class ChatContractsTests
{
    private static readonly MessagePackSerializerOptions Untrusted =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);

    [Fact]
    public void ChatChannelValuesAreStableAndCoverEveryRequestedScope()
    {
        Assert.Equal((byte)1, (byte)ChatChannelKindV1.World);
        Assert.Equal((byte)2, (byte)ChatChannelKindV1.Region);
        Assert.Equal((byte)3, (byte)ChatChannelKindV1.Guild);
        Assert.Equal((byte)4, (byte)ChatChannelKindV1.Alliance);
        Assert.Equal((byte)5, (byte)ChatChannelKindV1.Party);
        Assert.Equal((byte)6, (byte)ChatChannelKindV1.Whisper);
    }

    [Fact]
    public void ChatSendRequestContainsOnlyPlainTextAndWhisperRecipient()
    {
        var request = Send(ChatChannelKindV1.Guild);
        var payload = MessagePackSerializer.Serialize(request);
        var reader = new MessagePackReader(payload);

        Assert.True(request.IsValid());
        Assert.Equal(10, reader.ReadArrayHeader());
        Assert.Equal(1, reader.ReadInt32());
        Assert.Equal(request, MessagePackSerializer.Deserialize<ChatSendRequestV1>(payload, Untrusted));
        Assert.False((request with { RecipientCharacterId = 42 }).IsValid());
        Assert.True((request with { Text = "[color=red]literal text[/color]" }).IsValid());
        Assert.False((request with { Text = "line 1\nline 2" }).IsValid());
    }

    [Fact]
    public void WhisperMustNameAnotherCharacterAndOtherChannelsCannotSupplyRecipient()
    {
        Assert.True((Send(ChatChannelKindV1.Whisper) with { RecipientCharacterId = 43 }).IsValid());
        Assert.True((Send(ChatChannelKindV1.Whisper) with { RecipientCharacterName = "Pilot Name" }).IsValid());
        Assert.False((Send(ChatChannelKindV1.Whisper) with
            { RecipientCharacterId = 43, RecipientCharacterName = "Pilot Name" }).IsValid());
        Assert.False((Send(ChatChannelKindV1.Whisper) with { RecipientCharacterId = 42 }).IsValid());
        Assert.False((Send(ChatChannelKindV1.Whisper) with { RecipientCharacterName = " " }).IsValid());
        Assert.False((Send(ChatChannelKindV1.Whisper)).IsValid());
        Assert.False((Send(ChatChannelKindV1.World) with { RecipientCharacterId = 43 }).IsValid());
        Assert.False((Send(ChatChannelKindV1.World) with { RecipientCharacterName = "Pilot Name" }).IsValid());
    }

    [Fact]
    public void ReadRequestRequiresUniqueBoundedCursorsForRequestedChannels()
    {
        var request = Read();
        Assert.True(request.IsValid());
        Assert.False((request with { Channels = [request.Channels[0], request.Channels[0]] }).IsValid());
        Assert.False((request with { Channels = [] }).IsValid());
        Assert.False((request with { Channels = [request.Channels[0] with { Cursor = "0-0\r\nDEL *" }] }).IsValid());
        Assert.False((request with { Channels = [request.Channels[0] with { Cursor = "1-2-3" }] }).IsValid());
        Assert.False((request with { Channels = [null!] }).IsValid());
    }

    [Fact]
    public void ReadResultCannotReturnUnrequestedChannelsOrPartialAuthorization()
    {
        var request = Read();
        var message = new ChatMessageV1
        {
            Channel = ChatChannelKindV1.World,
            MessageId = "1730000000000-0",
            SenderCharacterId = 42,
            SenderName = "Pilot",
            Text = "Hello, universe",
            CreatedAtUtc = DateTime.UtcNow
        };
        var result = new ChatReadResultV1
        {
            CorrelationId = request.CorrelationId,
            Accepted = true,
            ReasonCode = "read",
            Cursors = [request.Channels[0], request.Channels[1] with { ScopeId = "li-01" }],
            Messages = [message]
        };

        Assert.True(result.IsValidFor(request));
        Assert.False((result with { Messages = [message with { Channel = ChatChannelKindV1.Guild }] }).IsValidFor(request));
        Assert.False((result with { Cursors = request.Channels[..1] }).IsValidFor(request));
        Assert.False((result with { Cursors = request.Channels }).IsValidFor(request));
        Assert.False((result with { Messages = [null!] }).IsValidFor(request));
    }

    private static ChatSendRequestV1 Send(ChatChannelKindV1 channel) => new()
    {
        CorrelationId = Guid.NewGuid(),
        OperationId = Guid.NewGuid(),
        AccountId = Guid.NewGuid(),
        SessionId = Guid.NewGuid(),
        CharacterId = 42,
        Channel = channel,
        Text = "Hello, universe"
    };

    private static ChatReadRequestV1 Read() => new()
    {
        CorrelationId = Guid.NewGuid(),
        AccountId = Guid.NewGuid(),
        SessionId = Guid.NewGuid(),
        CharacterId = 42,
        Channels = [
            new ChatChannelCursorV1 { Channel = ChatChannelKindV1.World, Cursor = "0-0" },
            new ChatChannelCursorV1 { Channel = ChatChannelKindV1.Region, Cursor = "1730000000000-0" }
        ]
    };
}
