using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models.Relics;

namespace SpireEconomy.SpireEconomyCode.BlackMarket;

internal static class BlackMarketNativePresentation
{
    internal static async Task ApplyLordsParasol(BlackMarketEvent market)
    {
        if (market.Owner is not { } owner || owner.GetRelic<LordsParasol>() is null || market.MerchantInventory is null)
            return;

        MerchantInventory inventory = market.MerchantInventory;
        if (!inventory.TryBeginPurchase())
            return;

        try
        {
            foreach (MerchantEntry entry in inventory.AllEntries)
                if (entry.IsStocked)
                    await entry.OnTryPurchaseUnsynchronized(inventory, ignoreCost: true);
        }
        finally
        {
            inventory.EndPurchase();
        }
    }
}
