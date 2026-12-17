using MegaCrit.Sts2.Core.Entities.Relics;

namespace SpireEconomy.SpireEconomyCode.BlackMarket;

/// <summary>
/// Describes the black market relic shelf without coupling its balance rules to the UI.
/// </summary>
public static class BlackMarketRelicStockPolicy
{
    public const int AncientRelicCount = 1;
    public const int StandardRelicCount = 2;
    public const int TotalRelicCount = 3;

    public static IReadOnlyList<RelicRarity> StandardSlotRarities { get; } =
        Array.AsReadOnly([RelicRarity.Uncommon, RelicRarity.Rare]);
}
