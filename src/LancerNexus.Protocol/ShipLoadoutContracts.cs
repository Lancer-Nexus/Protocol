using MessagePack;

namespace LancerNexus.Protocol;

/// <summary>
/// One item equipped to a named hardpoint on a player's ship.
/// HardpointName uses the original Freelancer casing (e.g. "HpWeapon01").
/// GoodId is the lowercase item nickname matching <see cref="EquipmentCatalogEntryV1.GoodId"/>.
/// </summary>
[MessagePackObject]
public sealed record ShipLoadoutSlotV1
{
    [Key(0)] public string HardpointName { get; init; } = "";
    [Key(1)] public string GoodId { get; init; } = "";
    /// <summary>Always 1 for equipment; may be > 1 for stacked consumables (nanobots, shield batteries).</summary>
    [Key(2)] public int Count { get; init; } = 1;

    public bool IsValid() =>
        TransferRequestValidation.RequiredText(HardpointName, 64) &&
        MarketContractValidation.ValidId(GoodId) &&
        GoodId.Length <= EquipmentCatalogEntryV1.MaxNicknameLength &&
        Count >= 1 && Count <= ShipLoadoutV1.MaxStackCount;
}

/// <summary>One cargo item (not mounted in a hardpoint).</summary>
[MessagePackObject]
public sealed record ShipCargoItemV1
{
    [Key(0)] public string GoodId { get; init; } = "";
    [Key(1)] public int Count { get; init; }
    [Key(2)] public bool IsMission { get; init; }

    public bool IsValid() =>
        MarketContractValidation.ValidId(GoodId) &&
        GoodId.Length <= EquipmentCatalogEntryV1.MaxNicknameLength &&
        Count >= 1 && Count <= ShipLoadoutV1.MaxCargoStack;
}

/// <summary>
/// Server-authoritative snapshot of a player's current ship, hardpoint loadout and cargo hold.
/// Extracted from the Freelancer save payload so the server can validate slot compatibility and
/// apply market transactions without re-parsing the binary save format.
/// </summary>
[MessagePackObject]
public sealed record ShipLoadoutV1
{
    public const int MaxSlots = 64;
    public const int MaxCargoItems = 512;
    /// <summary>Maximum units of one stacked consumable (nanobots, shield batteries).</summary>
    public const int MaxStackCount = 1_000;
    /// <summary>Maximum units of one cargo commodity stack.</summary>
    public const int MaxCargoStack = 1_000_000;

    [Key(0)] public int SchemaVersion { get; init; } = 1;
    /// <summary>Lowercase ship hull nickname, matching the market good id.</summary>
    [Key(1)] public string ShipGoodId { get; init; } = "";
    [Key(2)] public ShipLoadoutSlotV1[] Slots { get; init; } = [];
    [Key(3)] public ShipCargoItemV1[] Cargo { get; init; } = [];
    /// <summary>Character's current credit balance.</summary>
    [Key(4)] public long Money { get; init; }

    public bool IsValid() =>
        SchemaVersion == 1 &&
        MarketContractValidation.ValidId(ShipGoodId) &&
        ShipGoodId.Length <= EquipmentCatalogEntryV1.MaxNicknameLength &&
        Slots is { Length: <= MaxSlots } && Cargo is { Length: <= MaxCargoItems } &&
        Slots.All(s => s is not null && s.IsValid()) &&
        Cargo.All(c => c is not null && c.IsValid()) &&
        Money >= 0;
}

/// <summary>
/// One hardpoint definition on a ship hull as imported from the ship archetype INI.
/// Used by the server to validate slot compatibility without reading Client-side INI files.
/// </summary>
[MessagePackObject]
public sealed record ShipHardpointDefV1
{
    [Key(0)] public string HardpointName { get; init; } = "";
    /// <summary>Slot class key this hardpoint accepts, e.g. "hp_gun_special_6".</summary>
    [Key(1)] public string HpType { get; init; } = "";

    public bool IsValid() =>
        TransferRequestValidation.RequiredText(HardpointName, 64) &&
        TransferRequestValidation.RequiredText(HpType, EquipmentCatalogEntryV1.MaxNicknameLength);
}

/// <summary>
/// Complete hardpoint map for one ship hull as imported from the ship archetype INI.
/// Cached server-side so slot compatibility checks do not require the Client binary.
/// </summary>
[MessagePackObject]
public sealed record ShipHardpointMapV1
{
    public const int MaxHardpoints = 128;

    [Key(0)] public int SchemaVersion { get; init; } = 1;
    /// <summary>Lowercase ship hull nickname.</summary>
    [Key(1)] public string ShipGoodId { get; init; } = "";
    [Key(2)] public ShipHardpointDefV1[] Hardpoints { get; init; } = [];

    public bool IsValid() =>
        SchemaVersion == 1 &&
        MarketContractValidation.ValidId(ShipGoodId) &&
        ShipGoodId.Length <= EquipmentCatalogEntryV1.MaxNicknameLength &&
        Hardpoints is { Length: <= MaxHardpoints } &&
        Hardpoints.All(h => h is not null && h.IsValid()) &&
        Hardpoints.Select(h => h.HardpointName)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count() == Hardpoints.Length;

    /// <summary>
    /// Returns true when every slot in <paramref name="loadout"/> references a known hardpoint
    /// and each item's hp_type is compatible with that hardpoint's slot class.
    /// </summary>
    public bool IsLoadoutCompatible(ShipLoadoutV1 loadout, IReadOnlyDictionary<string, EquipmentCatalogEntryV1> catalog)
    {
        if (loadout is null || catalog is null) return false;
        var hardpointIndex = Hardpoints.ToDictionary(h => h.HardpointName, h => h.HpType,
            StringComparer.OrdinalIgnoreCase);
        foreach (var slot in loadout.Slots)
        {
            if (!hardpointIndex.TryGetValue(slot.HardpointName, out var slotHpType))
                return false;
            if (!catalog.TryGetValue(slot.GoodId, out var entry))
                return false;
            if (entry.HpType is not null &&
                !EquipmentSlotCompatibility.ItemFitsSlot(entry.HpType, slotHpType))
                return false;
        }
        return true;
    }
}
