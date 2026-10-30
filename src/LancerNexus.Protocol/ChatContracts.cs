using MessagePack;

namespace LancerNexus.Protocol;

/// <summary>MMORPG chat scopes. Scope membership is always resolved by the authoritative service.</summary>
public enum ChatChannelKindV1 : byte
{
    World = 1,
    Region = 2,
    Guild = 3,
    Alliance = 4,
    Party = 5,
    Whisper = 6
}

public enum ChatSendStatusV1 : byte
{
    Sent = 1,
    Duplicate = 2,
    Rejected = 3,
    SessionRejected = 4,
    NotFound = 5,
    MembershipRequired = 6,
    Unavailable = 7
}

public static class ChatContractValidation
{
    public const int MaximumMessageLength = 512;

    public static bool ValidMessageText(string? value) => value is { Length: > 0 and <= MaximumMessageLength } &&
        !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);

    public static bool ValidCursor(string? value)
    {
        if (value is not { Length: > 2 and <= 41 }) return false;
        var separator = value.IndexOf('-');
        return separator is > 0 and <= 20 && separator == value.LastIndexOf('-') &&
               separator < value.Length - 1 && value.AsSpan(0, separator).IndexOfAnyExceptInRange('0', '9') < 0 &&
               value.AsSpan(separator + 1).IndexOfAnyExceptInRange('0', '9') < 0 &&
               value.Length - separator - 1 <= 20;
    }

    public static bool ValidScopeId(string? value) => value is { Length: > 0 and <= 96 } &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}

/// <summary>
/// Sends plain text to one channel. The server derives the sender name and every channel scope from
/// the authenticated character's current placement and authoritative membership. A Whisper can address
/// its recipient by character ID or exact display name; the Gateway resolves names without publishing a directory.
/// </summary>
[MessagePackObject]
public sealed record ChatSendRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public Guid AccountId { get; init; }
    [Key(4)] public Guid SessionId { get; init; }
    [Key(5)] public long CharacterId { get; init; }
    [Key(6)] public ChatChannelKindV1 Channel { get; init; }
    [Key(7)] public long? RecipientCharacterId { get; init; }
    [Key(8)] public string Text { get; init; } = "";
    [Key(9)] public string? RecipientCharacterName { get; init; }

    public bool IsValid()
    {
        if (SchemaVersion != 1 || CorrelationId == Guid.Empty || OperationId == Guid.Empty || AccountId == Guid.Empty ||
            SessionId == Guid.Empty || CharacterId <= 0 || !Enum.IsDefined(Channel) ||
            !ChatContractValidation.ValidMessageText(Text)) return false;
        var recipientIdValid = RecipientCharacterId is > 0 && RecipientCharacterId != CharacterId;
        var recipientNameValid = RecipientCharacterName is not null &&
            SocialContractValidation.ValidDisplayName(RecipientCharacterName, 96);
        return Channel == ChatChannelKindV1.Whisper
            ? RecipientCharacterId is not null && RecipientCharacterName is null && recipientIdValid ||
              RecipientCharacterId is null && recipientNameValid
            : RecipientCharacterId is null && RecipientCharacterName is null;
    }
}

[MessagePackObject]
public sealed record ChatSendResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid OperationId { get; init; }
    [Key(3)] public ChatSendStatusV1 Status { get; init; }
    [Key(4)] public string ReasonCode { get; init; } = "";
    [Key(5)] public string? MessageId { get; init; }

    public bool IsValidFor(ChatSendRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && OperationId == request.OperationId &&
        Enum.IsDefined(Status) && AdminQuery.ValidIdentifier(ReasonCode) &&
        (Status is ChatSendStatusV1.Sent or ChatSendStatusV1.Duplicate
            ? ChatContractValidation.ValidCursor(MessageId) &&
              (Status == ChatSendStatusV1.Sent && ReasonCode == "sent" ||
               Status == ChatSendStatusV1.Duplicate && ReasonCode == "duplicate")
            : MessageId is null && ReasonCode is not "sent" and not "duplicate");
}

/// <summary>Cursor for one client-visible chat channel. Cursors are opaque and scoped to the character.</summary>
[MessagePackObject]
public sealed record ChatChannelCursorV1
{
    [Key(0)] public ChatChannelKindV1 Channel { get; init; }
    [Key(1)] public string Cursor { get; init; } = "0-0";
    [Key(2)] public string? ScopeId { get; init; }

    public bool IsValid() => Enum.IsDefined(Channel) && Cursor is { Length: > 0 and <= 64 } &&
        ChatContractValidation.ValidCursor(Cursor) &&
        (ScopeId is null || ChatContractValidation.ValidScopeId(ScopeId)) &&
        (Channel is not (ChatChannelKindV1.World or ChatChannelKindV1.Whisper) || ScopeId is null);
}

[MessagePackObject]
public sealed record ChatReadRequestV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public Guid AccountId { get; init; }
    [Key(3)] public Guid SessionId { get; init; }
    [Key(4)] public long CharacterId { get; init; }
    [Key(5)] public ChatChannelCursorV1[] Channels { get; init; } = [];

    public bool IsValid() => SchemaVersion == 1 && CorrelationId != Guid.Empty && AccountId != Guid.Empty &&
        SessionId != Guid.Empty && CharacterId > 0 && Channels is { Length: > 0 and <= 6 } &&
        Channels.All(channel => channel is not null && channel.IsValid()) &&
        Channels.Select(channel => channel.Channel).Distinct().Count() == Channels.Length;
}

[MessagePackObject]
public sealed record ChatMessageV1
{
    [Key(0)] public ChatChannelKindV1 Channel { get; init; }
    [Key(1)] public string MessageId { get; init; } = "";
    [Key(2)] public long SenderCharacterId { get; init; }
    [Key(3)] public string SenderName { get; init; } = "";
    [Key(4)] public string Text { get; init; } = "";
    [Key(5)] public DateTime CreatedAtUtc { get; init; }
    [Key(6)] public string? ScopeId { get; init; }
    [Key(7)] public long? RecipientCharacterId { get; init; }

    public bool IsValid() => Enum.IsDefined(Channel) && ChatContractValidation.ValidCursor(MessageId) &&
        SenderCharacterId > 0 && SocialContractValidation.ValidDisplayName(SenderName, 96) &&
        ChatContractValidation.ValidMessageText(Text) && CreatedAtUtc.Kind == DateTimeKind.Utc &&
        (ScopeId is null || ChatContractValidation.ValidScopeId(ScopeId)) &&
        (Channel switch
        {
            ChatChannelKindV1.World => ScopeId is null && RecipientCharacterId is null,
            ChatChannelKindV1.Region or ChatChannelKindV1.Guild or ChatChannelKindV1.Alliance or ChatChannelKindV1.Party =>
                ScopeId is { Length: > 0 } && RecipientCharacterId is null,
            ChatChannelKindV1.Whisper => ScopeId is null && RecipientCharacterId is > 0 &&
                RecipientCharacterId != SenderCharacterId,
            _ => false
        });
}

[MessagePackObject]
public sealed record ChatReadResultV1
{
    [Key(0)] public int SchemaVersion { get; init; } = 1;
    [Key(1)] public Guid CorrelationId { get; init; }
    [Key(2)] public bool Accepted { get; init; }
    [Key(3)] public string ReasonCode { get; init; } = "";
    [Key(4)] public ChatChannelCursorV1[] Cursors { get; init; } = [];
    [Key(5)] public ChatMessageV1[] Messages { get; init; } = [];

    public bool IsValidFor(ChatReadRequestV1 request) => request is not null && request.IsValid() &&
        SchemaVersion == 1 && CorrelationId == request.CorrelationId && AdminQuery.ValidIdentifier(ReasonCode) &&
        Cursors is not null && Messages is not null &&
        (Accepted
            ? ReasonCode == "read" && Cursors is { Length: <= 6 } && Cursors.Length == request.Channels.Length &&
              Cursors.All(cursor => cursor is not null && cursor.IsValid()) &&
              Cursors.All(cursor => cursor.Channel is ChatChannelKindV1.World or ChatChannelKindV1.Whisper ||
                  cursor.ScopeId is { Length: > 0 }) &&
              Messages is { Length: <= 200 } && Messages.All(message => message is not null && message.IsValid()) &&
              Cursors.Select(cursor => cursor.Channel).Distinct().Count() == Cursors.Length &&
              Cursors.All(cursor => request.Channels.Any(requested => requested.Channel == cursor.Channel)) &&
              Messages.All(message => request.Channels.Any(requested => requested.Channel == message.Channel) &&
                  Cursors.Any(cursor => cursor.Channel == message.Channel && cursor.ScopeId == message.ScopeId))
            : ReasonCode is "session_rejected" or "character_not_found" or "membership_required" or "unavailable" &&
              Cursors.Length == 0 && Messages.Length == 0);
}
