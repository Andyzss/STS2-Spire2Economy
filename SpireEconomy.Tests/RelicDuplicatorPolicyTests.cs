using SpireEconomy.SpireEconomyCode.RelicDuplicator;
using Xunit;

namespace SpireEconomy.Tests;

public sealed class RelicDuplicatorPolicyTests
{
    [Fact]
    public void SacrificeAndDuplicateUseSeparateLifecycleChecks()
    {
        RelicDuplicatorSafetyFacts facts = SafeStandard() with { OverridesAfterObtained = true };

        Assert.True(RelicDuplicatorPolicy.CanBeSacrificed(facts));
        Assert.False(RelicDuplicatorPolicy.CanBeDuplicated(facts));
    }

    [Fact]
    public void StarterRequiresExplicitMultiInstanceApprovalToDuplicate()
    {
        RelicDuplicatorSafetyFacts facts = SafeStandard() with
        {
            RarityCategory = RelicDuplicatorRarityCategory.Starter,
            IsTradable = false,
            IsStarterRemovalSafe = true,
            IsStarterMultiInstanceSafe = false
        };

        Assert.True(RelicDuplicatorPolicy.CanBeSacrificed(facts));
        Assert.False(RelicDuplicatorPolicy.CanBeDuplicated(facts));
        Assert.True(RelicDuplicatorPolicy.CanBeDuplicated(
            facts with { IsStarterMultiInstanceSafe = true }));
    }

    [Theory]
    [InlineData(RelicDuplicatorRarityCategory.Blocked, false, false, false)]
    [InlineData(RelicDuplicatorRarityCategory.Standard, true, false, false)]
    [InlineData(RelicDuplicatorRarityCategory.Standard, false, true, false)]
    [InlineData(RelicDuplicatorRarityCategory.Standard, false, false, true)]
    public void UnsafeRelicsAreRejectedByBothOperations(
        RelicDuplicatorRarityCategory rarity,
        bool petSemantics,
        bool stackable,
        bool unsafeGlobalState)
    {
        RelicDuplicatorSafetyFacts facts = SafeStandard() with
        {
            RarityCategory = rarity,
            HasPetSemantics = petSemantics,
            IsStackable = stackable,
            IsKnownUnsafeGlobalState = unsafeGlobalState
        };

        Assert.False(RelicDuplicatorPolicy.CanBeSacrificed(facts));
        Assert.False(RelicDuplicatorPolicy.CanBeDuplicated(facts));
    }

    [Fact]
    public void UnknownModRelicsAreRejectedByDefault()
    {
        RelicDuplicatorSafetyFacts facts = SafeStandard() with { IsBuiltIn = false };

        Assert.False(RelicDuplicatorPolicy.CanBeSacrificed(facts));
        Assert.False(RelicDuplicatorPolicy.CanBeDuplicated(facts));
    }

    private static RelicDuplicatorSafetyFacts SafeStandard() => new(
        IsOwnedAndActive: true,
        IsBuiltIn: true,
        RarityCategory: RelicDuplicatorRarityCategory.Standard,
        IsTradable: true,
        IsUsedOrSpecialForm: false,
        HasPickupEffect: false,
        HasPetSemantics: false,
        IsStackable: false,
        OverridesAfterObtained: false,
        OverridesAfterRemoved: false,
        IsKnownUnsafeGlobalState: false,
        IsStarterRemovalSafe: false,
        IsStarterMultiInstanceSafe: false);
}
