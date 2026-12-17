using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using SpireEconomy.SpireEconomyCode.BlackMarket;
using SpireEconomy.SpireEconomyCode.Configuration;
using SpireEconomy.SpireEconomyCode.RelicDuplicator;

namespace SpireEconomy.SpireEconomyCode.Patches;

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyNextEvent))]
internal static class EconomyEventSelectionPatch
{
    private static void Postfix(IRunState runState, ref EventModel __result)
    {
        if (runState is not RunState state || runState.GameMode == GameMode.Blitz ||
            __result is BlackMarketEvent or RelicDuplicatorEvent or AncientEventModel or
                ByrdonisNest or WaterfallOfObviousSecrets or WuppyInTrouble or
                MuseumOfTorture or ShrineOfTheWarlord or ThermaeNonupeipe)
            return;

        // Keep mod rolls out of the vanilla unknown-room RNG stream. Location and seed
        // are shared by all peers and stable if the same room is loaded again.
        Rng rng = new(runState.Rng.Seed, $"{MainFile.ModId}.Event.{state.RunLocation}");
        BlackMarketEvent blackMarket = ModelDb.Event<BlackMarketEvent>();
        if (TryReplaceEvent(
                rng,
                state,
                blackMarket,
                EconomyConfig.BlackMarketEventWeightPercent,
                eligible: true,
                ref __result))
            return;

        RelicDuplicatorEvent duplicator = ModelDb.Event<RelicDuplicatorEvent>();
        TryReplaceEvent(
            rng,
            state,
            duplicator,
            EconomyConfig.RelicDuplicatorEventWeightPercent,
            EconomyConfig.RelicDuplicatorEnabled && RelicDuplicatorEvent.CanNaturallyAppear(runState),
            ref __result);
    }

    private static bool TryReplaceEvent(
        Rng rng,
        RunState state,
        EventModel candidate,
        int chancePercent,
        bool eligible,
        ref EventModel result)
    {
        int chance = Math.Clamp(chancePercent, 0, 100);
        bool alreadyVisited = state.VisitedEventIds.Contains(candidate.Id);
        bool alreadySelected = result.Id == candidate.Id;
        if (!ConfiguredEventSelection.CanRoll(
                enabled: true,
                eligible,
                chance,
                alreadyVisited,
                alreadySelected))
            return false;

        int roll = rng.NextInt(100);
        if (!ConfiguredEventSelection.ShouldReplace(
                roll,
                chance,
                alreadyVisited,
                alreadySelected))
            return false;

        result = candidate;
        return true;
    }
}

public static class ConfiguredEventSelection
{
    public static bool CanRoll(
        bool enabled,
        bool eligible,
        int chancePercent,
        bool alreadyVisited,
        bool alreadySelected) =>
        enabled &&
        eligible &&
        Math.Clamp(chancePercent, 0, 100) > 0 &&
        !alreadyVisited &&
        !alreadySelected;

    public static bool ShouldReplace(int roll, int chancePercent, bool alreadyVisited, bool alreadySelected)
    {
        int chance = Math.Clamp(chancePercent, 0, 100);
        return !alreadyVisited && !alreadySelected && roll >= 0 && roll < chance;
    }
}

// Kept as a stable compatibility facade for existing tests and integrations.
public static class BlackMarketEventSelection
{
    public static bool ShouldReplace(int roll, int chancePercent, bool alreadyVisited, bool alreadySelected) =>
        ConfiguredEventSelection.ShouldReplace(roll, chancePercent, alreadyVisited, alreadySelected);
}
