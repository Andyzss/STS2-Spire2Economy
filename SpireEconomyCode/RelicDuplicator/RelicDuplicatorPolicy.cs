namespace SpireEconomy.SpireEconomyCode.RelicDuplicator;

public enum RelicDuplicatorRarityCategory
{
    Standard,
    Starter,
    Blocked
}

public readonly record struct RelicDuplicatorSafetyFacts(
    bool IsOwnedAndActive,
    bool IsBuiltIn,
    RelicDuplicatorRarityCategory RarityCategory,
    bool IsTradable,
    bool IsUsedOrSpecialForm,
    bool HasPickupEffect,
    bool HasPetSemantics,
    bool IsStackable,
    bool OverridesAfterObtained,
    bool OverridesAfterRemoved,
    bool IsKnownUnsafeGlobalState,
    bool IsStarterRemovalSafe,
    bool IsStarterMultiInstanceSafe);

/// <summary>
/// Pure eligibility policy. The game-model adapter lives in <see cref="RelicDuplicatorRules"/>.
/// </summary>
public static class RelicDuplicatorPolicy
{
    public static bool CanBeSacrificed(RelicDuplicatorSafetyFacts facts)
    {
        if (!PassesCommonSafety(facts) || facts.OverridesAfterRemoved)
            return false;

        return facts.RarityCategory == RelicDuplicatorRarityCategory.Starter
            ? facts.IsStarterRemovalSafe
            : facts.IsTradable;
    }

    public static bool CanBeDuplicated(RelicDuplicatorSafetyFacts facts)
    {
        if (!PassesCommonSafety(facts) || facts.OverridesAfterObtained || facts.OverridesAfterRemoved)
            return false;

        return facts.RarityCategory == RelicDuplicatorRarityCategory.Starter
            ? facts.IsStarterMultiInstanceSafe
            : facts.IsTradable;
    }

    private static bool PassesCommonSafety(RelicDuplicatorSafetyFacts facts) =>
        facts.IsOwnedAndActive &&
        facts.IsBuiltIn &&
        facts.RarityCategory != RelicDuplicatorRarityCategory.Blocked &&
        !facts.IsUsedOrSpecialForm &&
        !facts.HasPickupEffect &&
        !facts.HasPetSemantics &&
        !facts.IsStackable &&
        !facts.IsKnownUnsafeGlobalState;
}
