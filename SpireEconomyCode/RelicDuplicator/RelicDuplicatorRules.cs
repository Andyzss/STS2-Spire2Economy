using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;

namespace SpireEconomy.SpireEconomyCode.RelicDuplicator;

public static class RelicDuplicatorRules
{
    private static readonly HashSet<string> SafeStarterRemovalTypes =
    [
        "BlackBlood", "BurningBlood", "CrackedCore", "DivineDestiny",
        "DivineRight", "InfusedCore", "RingOfTheDrake", "RingOfTheSnake"
    ];

    private static readonly HashSet<string> SafeStarterMultiInstanceTypes =
    [
        "BlackBlood", "BurningBlood", "CrackedCore", "DivineDestiny",
        "DivineRight", "InfusedCore", "RingOfTheDrake", "RingOfTheSnake"
    ];

    private static readonly HashSet<string> UnsafeGlobalStateTypes =
    [
        "LordsParasol", "MembershipCard", "TheCourier", "WingedBoots"
    ];

    public static bool CanBeSacrificed(Player player, RelicModel relic) =>
        RelicDuplicatorPolicy.CanBeSacrificed(CreateSafetyFacts(player, relic));

    public static bool CanBeDuplicated(Player player, RelicModel relic) =>
        RelicDuplicatorPolicy.CanBeDuplicated(CreateSafetyFacts(player, relic));

    public static IReadOnlyList<RelicModel> GetSacrificeCandidates(Player player) =>
        player.Relics
            .Where(relic => CanBeSacrificed(player, relic))
            .Where(sacrifice => player.Relics.Any(target =>
                !ReferenceEquals(target, sacrifice) && CanBeDuplicated(player, target)))
            .ToList();

    public static IReadOnlyList<RelicModel> GetDuplicateTargets(Player player, RelicModel sacrifice) =>
        player.Relics
            .Where(target => !ReferenceEquals(target, sacrifice))
            .Where(target => CanBeDuplicated(player, target))
            .ToList();

    public static bool HasEligiblePair(Player player) => GetSacrificeCandidates(player).Count > 0;

    private static RelicDuplicatorSafetyFacts CreateSafetyFacts(Player player, RelicModel relic)
    {
        string typeName = relic.GetType().Name;
        RelicDuplicatorRarityCategory rarityCategory = relic.Rarity switch
        {
            RelicRarity.Starter => RelicDuplicatorRarityCategory.Starter,
            RelicRarity.None or RelicRarity.Event or RelicRarity.Ancient =>
                RelicDuplicatorRarityCategory.Blocked,
            _ => RelicDuplicatorRarityCategory.Standard
        };

        bool unsafeProgressionType =
            typeName.Contains("Story", StringComparison.OrdinalIgnoreCase) ||
            typeName.Contains("Quest", StringComparison.OrdinalIgnoreCase) ||
            typeName.StartsWith("Neow", StringComparison.OrdinalIgnoreCase);

        return new RelicDuplicatorSafetyFacts(
            IsOwnedAndActive: ReferenceEquals(relic.Owner, player) &&
                              player.Relics.Contains(relic) &&
                              !relic.HasBeenRemovedFromState,
            IsBuiltIn: ReferenceEquals(relic.GetType().Assembly, typeof(RelicModel).Assembly),
            RarityCategory: rarityCategory,
            IsTradable: relic.IsTradable,
            IsUsedOrSpecialForm: relic.IsUsedUp || relic.IsMelted || relic.IsWax,
            HasPickupEffect: relic.HasUponPickupEffect,
            HasPetSemantics: relic.SpawnsPets || relic.AddsPet,
            IsStackable: relic.IsStackable,
            OverridesAfterObtained: OverridesLifecycle(relic.GetType(), nameof(RelicModel.AfterObtained)),
            OverridesAfterRemoved: OverridesLifecycle(relic.GetType(), nameof(RelicModel.AfterRemoved)),
            IsKnownUnsafeGlobalState: unsafeProgressionType || UnsafeGlobalStateTypes.Contains(typeName),
            IsStarterRemovalSafe: SafeStarterRemovalTypes.Contains(typeName),
            IsStarterMultiInstanceSafe: SafeStarterMultiInstanceTypes.Contains(typeName));
    }

    private static bool OverridesLifecycle(Type relicType, string methodName)
    {
        MethodInfo? method = AccessTools.Method(relicType, methodName, Type.EmptyTypes);
        return method is not null && method.DeclaringType != typeof(RelicModel);
    }
}
