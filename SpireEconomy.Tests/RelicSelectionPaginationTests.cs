using SpireEconomy.SpireEconomyCode.Patches;
using SpireEconomy.SpireEconomyCode.RelicDuplicator;
using Xunit;

namespace SpireEconomy.Tests;

public sealed class RelicSelectionPaginationTests
{
    [Fact]
    public void EveryPageFitsTheVanillaRelicSelectionScreen()
    {
        int[] relics = Enumerable.Range(0, 23).ToArray();

        Assert.Equal(3, RelicSelectionPagination.GetPageCount(relics.Length));
        Assert.Equal(8, RelicSelectionPagination.GetPage(relics, 0).Count);
        Assert.Equal(8, RelicSelectionPagination.GetPage(relics, 1).Count);
        Assert.Equal(7, RelicSelectionPagination.GetPage(relics, 2).Count);
    }

    [Fact]
    public void PagesContainEveryRelicExactlyOnce()
    {
        int[] relics = Enumerable.Range(0, 19).ToArray();
        List<int> paged = [];

        for (int page = 0; page < RelicSelectionPagination.GetPageCount(relics.Length); page++)
            paged.AddRange(RelicSelectionPagination.GetPage(relics, page));

        Assert.Equal(relics, paged);
    }

    [Fact]
    public void DisabledEventDoesNotConsumeAnEventRoll()
    {
        Assert.False(ConfiguredEventSelection.CanRoll(
            enabled: false,
            eligible: true,
            chancePercent: 100,
            alreadyVisited: false,
            alreadySelected: false));
    }

    [Theory]
    [InlineData(0, 3, true)]
    [InlineData(2, 3, true)]
    [InlineData(3, 3, false)]
    [InlineData(99, 100, true)]
    public void DuplicatorChanceUsesConfiguredPercentage(int roll, int chance, bool expected) =>
        Assert.Equal(expected, ConfiguredEventSelection.ShouldReplace(
            roll,
            chance,
            alreadyVisited: false,
            alreadySelected: false));
}
