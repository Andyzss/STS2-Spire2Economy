using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using SpireEconomy.SpireEconomyCode.BlackMarket;

namespace SpireEconomy.SpireEconomyCode.Debt;

public sealed class MerchantRepaymentMessage : ICustomTargetedMessage
{
    public RunLocation Location { get; private set; }
    public bool IsRewardMessage => false;
    public bool ShouldBroadcast => true;

    private int Amount { get; set; }
    private int PreviousDebt { get; set; }

    internal static async Task Repay(MerchantInventory inventory, int amount)
    {
        if (inventory.IsBlitzShop || !inventory.TryBeginPurchase())
            return;

        try
        {
            Player player = inventory.Player;
            MerchantRepaymentMessage message = new()
            {
                Location = player.RunState.RunLocation,
                Amount = amount,
                PreviousDebt = DebtManager.GetDebt(player)
            };
            if (await DebtManager.TryRepayAsync(player, amount, message.PreviousDebt) &&
                player.RunState.Players.Count > 1)
                CustomTargetedMessageWrapper.Send(message);
        }
        finally
        {
            inventory.EndPurchase();
        }
    }

    public void HandleMessage(ulong senderId)
    {
        RunState? state = RunManager.Instance.DebugOnlyGetState();
        if (state is null || state.RunLocation != Location || state.GameMode == GameMode.Blitz ||
            state.CurrentRoom is not (MerchantRoom or EventRoom { CanonicalEvent: BlackMarketEvent }) ||
            state.Players.FirstOrDefault(player => player.NetId == senderId) is not { } sender)
            return;

        TaskHelper.RunSafely(DebtManager.TryRepayAsync(sender, Amount, PreviousDebt));
    }

    public void Serialize(PacketWriter writer)
    {
        Location.Serialize(writer);
        writer.WriteInt(Amount);
        writer.WriteInt(PreviousDebt);
    }

    public void Deserialize(PacketReader reader)
    {
        RunLocation location = default;
        location.Deserialize(reader);
        Location = location;
        Amount = reader.ReadInt();
        PreviousDebt = reader.ReadInt();
    }
}
