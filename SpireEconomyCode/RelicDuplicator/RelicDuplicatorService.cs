using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace SpireEconomy.SpireEconomyCode.RelicDuplicator;

public static class RelicDuplicatorService
{
    private static readonly ConditionalWeakTable<Player, SemaphoreSlim> PlayerLocks = new();

    public static async Task<bool> TryDuplicate(
        Player player,
        RelicModel sacrifice,
        RelicModel target)
    {
        SemaphoreSlim gate = PlayerLocks.GetValue(player, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            if (ReferenceEquals(sacrifice, target) ||
                !RelicDuplicatorRules.CanBeSacrificed(player, sacrifice) ||
                !RelicDuplicatorRules.CanBeDuplicated(player, target))
                return false;

            int relicCountBefore = player.Relics.Count;
            int sacrificeIndex = FindIndex(player.Relics, sacrifice);
            if (sacrificeIndex < 0)
                return false;

            RelicModel sacrificeSnapshot;
            RelicModel duplicate;
            try
            {
                // Selected relics are already mutable player-owned instances. Preserve the
                // sacrifice's current state for rollback instead of calling ToMutable,
                // which is valid only on canonical models.
                sacrificeSnapshot = (RelicModel)sacrifice.ClonePreservingMutability();
                duplicate = target.CanonicalInstance.ToMutable();
            }
            catch (Exception exception)
            {
                MainFile.Logger.Error($"Relic Duplicator could not prepare transaction: {exception}");
                return false;
            }

            bool duplicateAdded = false;
            bool sacrificeRemoved = false;

            try
            {
                await RelicCmd.Obtain(duplicate, player, sacrificeIndex);
                duplicateAdded = player.Relics.Contains(duplicate);
                if (!duplicateAdded || player.Relics.Count != relicCountBefore + 1)
                    throw new InvalidOperationException("Duplicated relic was not added exactly once.");

                await RelicCmd.Remove(sacrifice);
                sacrificeRemoved = !player.Relics.Contains(sacrifice);
                if (!sacrificeRemoved || player.Relics.Count != relicCountBefore)
                    throw new InvalidOperationException("Sacrificed relic was not removed exactly once.");

                return true;
            }
            catch (Exception exception)
            {
                MainFile.Logger.Error($"Relic Duplicator transaction failed: {exception}");
                // Awaited game commands can mutate the collection before a lifecycle hook
                // throws, so derive rollback state from the authoritative relic list.
                duplicateAdded = player.Relics.Contains(duplicate);
                sacrificeRemoved = !player.Relics.Contains(sacrifice);
                await TryRollback(
                    player,
                    duplicate,
                    duplicateAdded,
                    sacrificeSnapshot,
                    sacrificeRemoved,
                    sacrificeIndex,
                    relicCountBefore);
                return false;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task TryRollback(
        Player player,
        RelicModel duplicate,
        bool duplicateAdded,
        RelicModel sacrificeSnapshot,
        bool sacrificeRemoved,
        int sacrificeIndex,
        int expectedCount)
    {
        try
        {
            if (duplicateAdded && player.Relics.Contains(duplicate))
                await RelicCmd.Remove(duplicate);

            if (sacrificeRemoved && player.Relics.Count < expectedCount)
            {
                int restoreIndex = Math.Clamp(sacrificeIndex, 0, player.Relics.Count);
                await RelicCmd.Obtain(sacrificeSnapshot, player, restoreIndex);
            }

            if (player.Relics.Count != expectedCount)
                MainFile.Logger.Error(
                    $"Relic Duplicator rollback count mismatch: expected {expectedCount}, got {player.Relics.Count}.");
        }
        catch (Exception rollbackException)
        {
            MainFile.Logger.Error($"Relic Duplicator rollback failed: {rollbackException}");
        }
    }

    private static int FindIndex(IReadOnlyList<RelicModel> relics, RelicModel target)
    {
        for (int i = 0; i < relics.Count; i++)
        {
            if (ReferenceEquals(relics[i], target))
                return i;
        }

        return -1;
    }
}
