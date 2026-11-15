using MessagePack;

namespace LancerNexus.Protocol;

/// <summary>Server-side classification of an equipment item by its INI section type.</summary>
public enum EquipmentTypeV1 : byte
{
    Unknown = 0,
    PowerCore = 1,
    ShieldGenerator = 2,
    Engine = 3,
    Thruster = 4,
    Armor = 5,
    Gun = 6,
    Munition = 7,
    Shield = 8,
    Scanner = 9,
    Tractor = 10,
    CloakingDevice = 11,
    Mine = 12,
    MineDropper = 13,
    Countermeasure = 14,
    CountermeasureDropper = 15,
    ShieldBattery = 16,
    RepairKit = 17,
    CargoPod = 18,
    Commodity = 19,
    Light = 20,
    Tradelane = 21,
}

/// <summary>
/// Server-relevant stats for one equipment item read from the INI catalog.
/// Null stats are not applicable for the item's EquipmentType.
/// GoodId is the item's lowercase nickname, matching <see cref="MarketCatalogGoodV1.GoodId"/>.
/// </summary>
[MessagePackObject]
public sealed record EquipmentCatalogEntryV1
{
    public const int MaxNicknameLength = 128;

    [Key(0)] public string GoodId { get; init; } = "";
    [Key(1)] public EquipmentTypeV1 EquipmentType { get; init; }
    /// <summary>Slot class key from hp_type, e.g. "hp_gun_special_3". Null for items with no hardpoint.</summary>
    [Key(2)] public string? HpType { get; init; }
    [Key(3)] public float Mass { get; init; }
    [Key(4)] public float Volume { get; init; }
    [Key(5)] public float Hitpoints { get; init; }
    // PowerCore
    [Key(6)] public int? PowerCapacity { get; init; }
    [Key(7)] public int? PowerChargeRate { get; init; }
    [Key(8)] public int? ThrustCapacity { get; init; }
    [Key(9)] public int? ThrustChargeRate { get; init; }
    // ShieldGenerator
    [Key(10)] public float? ShieldMaxCapacity { get; init; }
    [Key(11)] public float? ShieldRegenerationRate { get; init; }
    [Key(12)] public float? ShieldOfflineRebuildTime { get; init; }
    [Key(13)] public float? ShieldConstantPowerDraw { get; init; }
    [Key(14)] public string? ShieldType { get; init; }
    // Engine
    [Key(15)] public float? EngineMaxForce { get; init; }
    [Key(16)] public float? EnginePowerUsage { get; init; }
    [Key(17)] public float? EngineCruisePowerUsage { get; init; }
    [Key(18)] public float? EngineCruiseChargeTime { get; init; }
    // Thruster
    [Key(19)] public int? ThrusterMaxForce { get; init; }
    [Key(20)] public int? ThrusterPowerUsage { get; init; }
    // Armor
    [Key(21)] public float? ArmorHitPtsScale { get; init; }
    // Gun
    [Key(22)] public float? GunPowerUsage { get; init; }
    [Key(23)] public float? GunRefireDelay { get; init; }
    [Key(24)] public float? GunMuzzleVelocity { get; init; }
    // Scanner
    [Key(25)] public float? ScannerRange { get; init; }
    [Key(26)] public float? ScannerCargoScanRange { get; init; }
    // CloakingDevice
    [Key(27)] public float? CloakInTime { get; init; }
    [Key(28)] public float? CloakOutTime { get; init; }
    [Key(29)] public float? CloakPowerUsage { get; init; }
    // Tractor
    [Key(30)] public float? TractorMaxLength { get; init; }
    [Key(31)] public float? TractorReachSpeed { get; init; }

    public bool IsValid() =>
        MarketContractValidation.ValidId(GoodId) && GoodId.Length <= MaxNicknameLength &&
        Enum.IsDefined(EquipmentType) && EquipmentType != EquipmentTypeV1.Unknown &&
        (HpType is null || HpType.Length is > 0 and <= MaxNicknameLength) &&
        (ShieldType is null || ShieldType.Length is > 0 and <= MaxNicknameLength) &&
        Mass >= 0 && Volume >= 0 && Hitpoints >= 0 &&
        (PowerCapacity is null or >= 0) && (PowerChargeRate is null or >= 0) &&
        (ThrustCapacity is null or >= 0) && (ThrustChargeRate is null or >= 0) &&
        (ShieldMaxCapacity is null or >= 0) && (ShieldRegenerationRate is null or >= 0) &&
        (ShieldOfflineRebuildTime is null or >= 0) && (ShieldConstantPowerDraw is null or >= 0) &&
        (EngineMaxForce is null or >= 0) && (EnginePowerUsage is null or >= 0) &&
        (EngineCruisePowerUsage is null or >= 0) && (EngineCruiseChargeTime is null or >= 0) &&
        (ThrusterMaxForce is null or >= 0) && (ThrusterPowerUsage is null or >= 0) &&
        (ArmorHitPtsScale is null or >= 0) &&
        (GunPowerUsage is null or >= 0) && (GunRefireDelay is null or >= 0) &&
        (GunMuzzleVelocity is null or >= 0) &&
        (ScannerRange is null or >= 0) && (ScannerCargoScanRange is null or >= 0) &&
        (CloakInTime is null or >= 0) && (CloakOutTime is null or >= 0) &&
        (CloakPowerUsage is null or >= 0) &&
        (TractorMaxLength is null or >= 0) && (TractorReachSpeed is null or >= 0);
}

/// <summary>
/// Slot compatibility rules derived from Freelancer's hp_type system.
/// Hardpoints with class N can hold items requiring class 1 through N.
/// Items requiring a simple fixed type (thruster, mine dropper, etc.) must match exactly.
/// </summary>
public static class EquipmentSlotCompatibility
{
    private static readonly string[] ClassedPrefixes =
    [
        "hp_gun_special_",
        "hp_turret_special_",
        "hp_fighter_shield_special_",
        "hp_elite_shield_special_",
        "hp_freighter_shield_special_",
    ];

    /// <summary>
    /// Returns true when an item with <paramref name="itemHpType"/> can be mounted on
    /// a hardpoint that accepts <paramref name="slotHpType"/>.
    /// </summary>
    public static bool ItemFitsSlot(string? itemHpType, string? slotHpType)
    {
        if (string.IsNullOrEmpty(itemHpType) || string.IsNullOrEmpty(slotHpType))
            return false;
        if (string.Equals(itemHpType, slotHpType, StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var prefix in ClassedPrefixes)
        {
            if (!itemHpType.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !slotHpType.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            var itemSpan = itemHpType.AsSpan(prefix.Length);
            var slotSpan = slotHpType.AsSpan(prefix.Length);
            if (int.TryParse(itemSpan, out int itemClass) &&
                int.TryParse(slotSpan, out int slotClass))
                return itemClass <= slotClass;
        }
        return false;
    }
}
