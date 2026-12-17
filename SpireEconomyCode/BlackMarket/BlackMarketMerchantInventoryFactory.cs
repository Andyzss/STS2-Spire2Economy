using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Random;
using SpireEconomy.SpireEconomyCode.Configuration;

namespace SpireEconomy.SpireEconomyCode.BlackMarket;

internal static class BlackMarketMerchantInventoryFactory
{
    internal const int CharacterRareCount = 2;
    internal const int ColorlessRareCount = 2;
    internal const int OffCharacterCardCount = 3;
    internal const int CardRemovalBaseCost = 200;

    private static readonly CardRarity[] OffCharacterCardRarities =
        [CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare];

    private static readonly Func<Player, List<MerchantPotionEntry>> GetDefaultPotionEntries =
        AccessTools.Method(typeof(MerchantInventory), "GetDefaultPotionEntries")
            .CreateDelegate<Func<Player, List<MerchantPotionEntry>>>();
    private static readonly HashSet<string> UnsafeSpecialRelicTypes =
    [
        "ChoicesParadox", "CursedPearl", "Storybook", "ScrollBoxes",
        "WongoCustomerAppreciationBadge", "WongosMysteryTicket"
    ];

    internal static MerchantInventory Create(Player player, Rng eventRng)
    {
        IEnumerable<CardModel> UnlockedCards(CardPoolModel pool) =>
            pool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(card => card.IsAllowedInRun(player.RunState));

        List<CardModel> characterRarePool = UnlockedCards(player.Character.CardPool)
            .Where(card => card.Rarity == CardRarity.Rare)
            .DistinctBy(card => card.Id)
            .ToList();
        List<CardModel> colorlessRarePool = ModelDb.AllSharedCardPools
            .Where(pool => pool.IsColorless)
            .SelectMany(UnlockedCards)
            .Where(card => card.Rarity == CardRarity.Rare)
            .DistinctBy(card => card.Id)
            .ToList();
        List<CardModel> offCharacterPool = player.UnlockState.Characters
            .Where(character => character.IsPlayable && character.Id != player.Character.Id)
            // Off-class players may have no arrows or Melody support. The Fool still
            // uses the complete native unlocked pool when shopping as that character.
            .Where(character => character is not Fool)
            .SelectMany(character => UnlockedCards(character.CardPool))
            .DistinctBy(card => card.Id)
            .ToList();

        List<MerchantCardEntry> characterEntries = [];
        List<MerchantCardEntry> colorlessEntries = [];
        AddCardSlots(characterEntries, player, characterRarePool, CardRarity.Rare, CharacterRareCount);
        foreach (CardRarity rarity in OffCharacterCardRarities)
            AddCardSlots(characterEntries, player, offCharacterPool, rarity, 1);
        AddCardSlots(colorlessEntries, player, colorlessRarePool, CardRarity.Rare, ColorlessRareCount);

        List<MerchantRelicEntry> relicEntries = [];
        foreach (RelicModel relic in SelectRelics(player, eventRng))
        {
            RelicModel mutableRelic = relic.ToMutable();
            if (!TryPrepareRelicForPlayer(mutableRelic, player))
                continue;

            MerchantRelicEntry entry = new(mutableRelic, player);
            if (relic.Rarity == RelicRarity.Ancient)
                BlackMarketAncientRelicCost.Register(entry, eventRng.NextInt(
                    BlackMarketAncientRelicCost.Minimum, BlackMarketAncientRelicCost.Maximum + 1));
            relicEntries.Add(entry);
        }

        MerchantInventory inventory = new(player, characterEntries, colorlessEntries, relicEntries,
            GetDefaultPotionEntries(player), new MerchantCardRemovalEntry(player), []);
        // Setup builds the cards, assigns network IDs and subscribes the native update callback.
        inventory.Setup();
        foreach (MerchantEntry entry in inventory.AllEntries)
            BlackMarketMerchantRegistry.Register(entry, useBlackMarketMarkup: entry is MerchantCardEntry);
        BlackMarketMerchantRegistry.Register(inventory);
        return inventory;
    }

    private static void AddCardSlots(List<MerchantCardEntry> entries, Player player,
        IReadOnlyCollection<CardModel> pool, CardRarity rarity, int count)
    {
        List<CardModel> rarityPool = pool.Where(card => card.Rarity == rarity).ToList();
        for (int i = 0; i < Math.Min(count, rarityPool.Count); i++)
            entries.Add(new MerchantCardEntry(player, rarityPool, rarity));
    }

    private static IEnumerable<RelicModel> SelectRelics(Player player, Rng eventRng)
    {
        List<RelicModel> result = [];
        player.PopulateRelicGrabBagIfNecessary(player.RunState.Rng.Shuffle);
        foreach (RelicRarity rarity in BlackMarketRelicStockPolicy.StandardSlotRarities)
        {
            RelicModel? relic = TryPullStandardRelic(player, rarity, result);
            if (relic is not null)
                result.Add(relic);
        }

        // The final slot promises an Ancient relic and carries a max-HP price. Do not mix Event
        // relics into it: those otherwise look like Ancient stock but correctly have no HP cost.
        List<RelicModel> special = ModelDb.AllRelics
            .Where(relic => relic.Rarity == RelicRarity.Ancient)
            .Where(relic => IsSafeSpecialRelic(player, relic))
            .OrderBy(relic => relic.Id.Entry, StringComparer.Ordinal)
            .ToList();
        if (special.Count > 0)
            result.Add(special[eventRng.NextInt(special.Count)]);

        // A heavily restricted or modded pool may not contain one of the promised rarities.
        // Fill any missing ordinary slot without ever duplicating an item already on the shelf.
        foreach (RelicRarity fallbackRarity in new[]
                 { RelicRarity.Uncommon, RelicRarity.Rare, RelicRarity.Common })
        {
            while (result.Count < BlackMarketRelicStockPolicy.TotalRelicCount)
            {
                RelicModel? fallback = TryPullStandardRelic(player, fallbackRarity, result);
                if (fallback is null)
                    break;
                result.Add(fallback);
            }
        }

        return result;
    }

    private static RelicModel? TryPullStandardRelic(
        Player player,
        RelicRarity rarity,
        IReadOnlyCollection<RelicModel> selected)
    {
        try
        {
            return player.RelicGrabBag.PullFromFront(rarity,
                candidate => candidate.Rarity == rarity && candidate.IsAllowed(player.RunState) &&
                             player.GetRelicById(candidate.Id) is null && selected.All(x => x.Id != candidate.Id),
                player.RunState);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static bool TryPrepareRelicForPlayer(RelicModel relic, Player player)
    {
        MethodInfo? setupForPlayer = AccessTools.Method(
            relic.GetType(),
            "SetupForPlayer",
            [typeof(Player)]);
        if (setupForPlayer is null)
            return true;

        try
        {
            setupForPlayer.Invoke(relic, [player]);
            return true;
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error(
                $"Black Market rejected relic {relic.Id}: SetupForPlayer failed: {exception}");
            return false;
        }
    }

    private static bool IsSafeSpecialRelic(Player player, RelicModel relic)
    {
        string typeName = relic.GetType().Name;
        if (!relic.IsAllowed(player.RunState) || player.GetRelicById(relic.Id) is not null ||
            relic.HasUponPickupEffect || relic.SpawnsPets || relic.AddsPet || relic.IsStackable ||
            typeName.StartsWith("Fake", StringComparison.Ordinal) ||
            typeName.StartsWith("Paels", StringComparison.Ordinal) ||
            typeName.StartsWith("Neow", StringComparison.Ordinal) ||
            UnsafeSpecialRelicTypes.Contains(typeName))
            return false;
        HashSet<string> denied = EconomyConfig.BlackMarketSpecialRelicDenylist
            .Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return !denied.Contains(relic.Id.Entry) && !denied.Contains(relic.Id.ToString());
    }
}
