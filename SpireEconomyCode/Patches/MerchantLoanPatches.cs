using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using SpireEconomy.SpireEconomyCode.Configuration;
using SpireEconomy.SpireEconomyCode.BlackMarket;
using SpireEconomy.SpireEconomyCode.Debt;
using System.Reflection;

namespace SpireEconomy.SpireEconomyCode.Patches;

internal static class MerchantFinancingReservations
{
    private static readonly FinancingReservationLedger<MerchantEntry, Reservation> Active = new();
    private static readonly object Gate = new();
    [ThreadStatic] private static MerchantEntry? _authorizedEntry;
    [ThreadStatic] private static MerchantEntry? _blockedEntry;

    internal static MerchantItemType GetItemType(MerchantEntry entry) => entry switch
    {
        MerchantCardEntry => MerchantItemType.Card,
        MerchantRelicEntry => MerchantItemType.Relic,
        MerchantPotionEntry => MerchantItemType.Potion,
        // Explicit project exception: paid card removal remains financeable in v0.1.
        MerchantCardRemovalEntry => MerchantItemType.CardRemoval,
        _ => MerchantItemType.Unsupported
    };

    internal static bool IsLoanEligible(MerchantEntry entry) =>
        GetItemType(entry) != MerchantItemType.Unsupported;

    internal static bool BeginAttempt(MerchantEntry entry, Player player, bool ignoreCost)
    {
        _authorizedEntry = null;
        _blockedEntry = null;
        MerchantPurchaseScope.ScopeState? scope = MerchantPurchaseScope.Current;
        if (scope is null || !scope.Matches(entry) ||
            scope.Source != PurchaseSource.PlayerInitiated)
            return false;

        int finalCost = entry.Cost;
        PurchaseContext context = new(
            PurchaseSource.PlayerInitiated,
            RequiresGoldPayment: !ignoreCost,
            FinalCost: finalCost,
            ItemType: GetItemType(entry));

        lock (Gate)
        {
            int pendingDebt = Active.SnapshotValues
                .Where(reservation => ReferenceEquals(reservation.Player, player))
                .Sum(reservation => reservation.Shortfall);
            int effectiveDebt = checked(DebtManager.GetDebt(player) + pendingDebt);
            FinancingDecision decision = MerchantFinancingPolicy.Evaluate(
                context,
                player.Gold,
                effectiveDebt,
                EconomyConfig.MaxDebt);
            if (!decision.Allowed)
                return false;

            if (Active.TryReserve(entry, new Reservation(player, finalCost, player.Gold, decision.Shortfall)))
            {
                _authorizedEntry = entry;
                return true;
            }
        }

        // A second callback for the same stock item must fail its affordability check.
        _blockedEntry = entry;
        return false;
    }

    internal static bool CanDisplayOrUseFinancing(MerchantEntry entry, Player player)
    {
        MerchantPurchaseScope.ScopeState? scope = MerchantPurchaseScope.Current;
        if (scope is null || !scope.Matches(entry) ||
            scope.Source is not (PurchaseSource.UiPreview or PurchaseSource.PlayerInitiated))
            return false;
        if (ReferenceEquals(_authorizedEntry, entry))
            return true;
        if (ReferenceEquals(_blockedEntry, entry) || Active.Contains(entry))
            return false;
        int shortfall = LoanService.GetPurchaseShortfall(player, entry.Cost);
        lock (Gate)
        {
            int pendingDebt = Active.SnapshotValues
                .Where(reservation => ReferenceEquals(reservation.Player, player))
                .Sum(reservation => reservation.Shortfall);
            return shortfall > 0 && LoanService.CanBorrowWithPending(player, shortfall, pendingDebt);
        }
    }

    internal static void EndSynchronousAttempt()
    {
        _authorizedEntry = null;
        _blockedEntry = null;
    }

    internal static bool TryGet(MerchantEntry entry, out Reservation reservation)
    {
        lock (Gate)
            return Active.TryGet(entry, out reservation!);
    }

    internal static void Release(MerchantEntry entry)
    {
        lock (Gate)
            Active.Release(entry);
    }

    internal static async Task<bool> CompleteFinancedPurchase(
        MerchantEntry entry,
        Task<bool> vanillaPurchase)
    {
        if (!TryGet(entry, out Reservation? reservation))
            return await vanillaPurchase;
        if (!reservation.Settlement.TryBegin())
            return await vanillaPurchase;

        try
        {
            bool purchased;
            try
            {
                purchased = await vanillaPurchase;
            }
            catch
            {
                // Restore only the wallet mutation. Vanilla currently mutates inventory/deck only
                // on success; item/removal rollback remains an upstream atomicity limitation.
                reservation.Player.Gold = reservation.GoldBefore;
                throw;
            }

            if (!purchased)
            {
                reservation.Player.Gold = reservation.GoldBefore;
                return false;
            }

            if (!await DebtManager.TryAddDebtAsync(reservation.Player, reservation.Shortfall))
                throw new InvalidOperationException(
                    "Financed merchant purchase completed without durable debt state.");

            return true;
        }
        finally
        {
            Release(entry);
        }
    }

    internal sealed record Reservation(Player Player, int Price, int GoldBefore, int Shortfall)
    {
        internal TransactionSettlementGate Settlement { get; } = new();
    }
}

[HarmonyPatch]
internal static class MerchantFinancingPreviewContextPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => MerchantUiTypes
        .Select(type => AccessTools.DeclaredMethod(type, "UpdateVisual"))
        .OfType<MethodBase>();

    private static readonly Type[] MerchantUiTypes =
    [
        typeof(NMerchantCard),
        typeof(NMerchantRelic),
        typeof(NMerchantPotion),
        typeof(NMerchantCardRemoval)
    ];

    private static void Prefix(NMerchantSlot __instance, out IDisposable __state) =>
        __state = MerchantPurchaseScope.Begin(__instance.Entry, PurchaseSource.UiPreview);

    private static void Finalizer(IDisposable? __state) => __state?.Dispose();
}

[HarmonyPatch]
internal static class MerchantPlayerPurchaseContextPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(MerchantInventory), "TryPurchaseEntryWithIdUnsynchronized", [typeof(uint)]);

    private static void Prefix(MerchantInventory __instance, uint __0, out IDisposable __state)
    {
        // Vanilla uses this same entry-ID path for the local choice and its replay on peers.
        MerchantEntry? entry = __instance.IsBlitzShop
            ? null
            : __instance.AllEntries.FirstOrDefault(item => item.Id == __0);
        __state = MerchantPurchaseScope.Begin(entry, PurchaseSource.PlayerInitiated);
    }

    private static void Finalizer(IDisposable? __state) => __state?.Dispose();
}

[HarmonyPatch(typeof(MerchantEntry), "get_EnoughGold")]
internal static class MerchantLoanAffordabilityPatch
{
    private static void Postfix(
        MerchantEntry __instance,
        Player ____player,
        ref bool __result)
    {
        if (!__result && MerchantFinancingReservations.IsLoanEligible(__instance))
            __result = MerchantFinancingReservations.CanDisplayOrUseFinancing(__instance, ____player);
    }
}

[HarmonyPatch(typeof(MerchantEntry), nameof(MerchantEntry.OnTryPurchaseUnsynchronized))]
internal static class MerchantLoanPurchasePatch
{
    private static bool Prefix(
        MerchantEntry __instance,
        MerchantInventory inventory,
        bool ignoreCost,
        out bool __state,
        ref Task<bool> __result)
    {
        if (!ignoreCost && __instance is MerchantRelicEntry { IsStocked: true } relic &&
            BlackMarketAncientRelicCost.TryGet(relic, out int cost) &&
            inventory.Player.Creature.MaxHp <= cost)
        {
            __state = false;
            __result = Task.FromResult(false);
            AccessTools.Method(typeof(MerchantEntry), "InvokePurchaseFailed")
                .Invoke(relic, [PurchaseStatus.FailureForbidden]);
            return false;
        }

        __state = MerchantFinancingReservations.BeginAttempt(__instance, inventory.Player, ignoreCost);
        return true;
    }

    private static void Postfix(
        MerchantEntry __instance,
        MerchantInventory inventory,
        bool ignoreCost,
        bool __state,
        ref Task<bool> __result)
    {
        if (__state)
            __result = MerchantFinancingReservations.CompleteFinancedPurchase(__instance, __result);
        __result = BlackMarketAncientRelicCost.ApplyAfterSuccessfulPurchase(
            __instance,
            inventory.Player,
            ignoreCost,
            __result);
    }
    private static void Finalizer(MerchantEntry __instance, bool __state, Exception? __exception)
    {
        MerchantFinancingReservations.EndSynchronousAttempt();
        if (__state && __exception is not null)
            MerchantFinancingReservations.Release(__instance);
    }
}
