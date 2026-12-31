using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppQuantum;
using MelonLoader;

[assembly: MelonInfo(typeof(WickedSharedLoot.Core), "WickedSharedLoot", "1.0.0", "CustomPlaytest")]
[assembly: MelonGame("Moon Studios", "NoRestForTheWicked")]

namespace WickedSharedLoot
{
    public class Core : MelonMod
    {
        internal static MelonLogger.Instance Log;

        internal static MelonPreferences_Entry<bool> Enabled;
        internal static MelonPreferences_Entry<bool> ShareItems;
        internal static MelonPreferences_Entry<bool> ShareGold;
        internal static MelonPreferences_Entry<string> ShareSources;
        internal static MelonPreferences_Entry<bool> SkipDroppedBags;
        internal static MelonPreferences_Entry<bool> NotifyReceivers;
        internal static MelonPreferences_Entry<bool> OverflowToHouseChest;
        internal static MelonPreferences_Entry<bool> LogShares;

        private const string DefaultSources =
            "Loot, StaticPickup, ViewSidePickup, WorldChest, Quest, Challenge, Bounty, Event, Payload, Farming";

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;

            var cat = MelonPreferences.CreateCategory("WickedSharedLoot", "Wicked Shared Loot (Playtest)");
            Enabled = cat.CreateEntry("Enabled", true,
                description: "[ALL PLAYERS MUST MATCH] Enable/disable the mod.");
            ShareItems = cat.CreateEntry("ShareItems", true,
                description: "[ALL PLAYERS MUST MATCH] Copy looted items to all other active players in the realm.");
            ShareGold = cat.CreateEntry("ShareGold", true,
                description: "[ALL PLAYERS MUST MATCH] Copy looted gold to all other active players in the realm.");
            ShareSources = cat.CreateEntry("ShareSources", DefaultSources,
                description: "[ALL PLAYERS MUST MATCH] Comma-separated NewInventoryItemSource values to share.");
            SkipDroppedBags = cat.CreateEntry("SkipDroppedBags", true,
                description: "[ALL PLAYERS MUST MATCH] Do not share items picked up from player-dropped bags.");
            NotifyReceivers = cat.CreateEntry("NotifyReceivers", true,
                description: "[ALL PLAYERS MUST MATCH] Show item/gold pickup notifications to receiving players.");
            OverflowToHouseChest = cat.CreateEntry("OverflowToHouseChest", true,
                description: "[ALL PLAYERS MUST MATCH] When inventory is full, send copied items to the player's house chest before falling back to dropping a bag.");
            LogShares = cat.CreateEntry("LogShares", true,
                description: "Log shared items/gold on verified frames.");

            MelonPreferences.Save();

            Sharing.Sources = ParseSources(ShareSources.Value);

            int ok = 0;
            int total = 0;

            Hook(ref ok, ref total, typeof(InventoryAPI), nameof(InventoryAPI.NotifyItemAdded),
                typeof(SimPatches), null, nameof(SimPatches.NotifyItemAdded_Postfix));
            Hook(ref ok, ref total, typeof(InventoryAPI), nameof(InventoryAPI.AddGold),
                typeof(SimPatches), null, nameof(SimPatches.AddGold_Postfix));
            Hook(ref ok, ref total, typeof(InventoryAPI), nameof(InventoryAPI.TransferContainerLootToHero),
                typeof(SimPatches), nameof(SimPatches.TransferToHero_Prefix), nameof(SimPatches.ChestScope_Postfix));
            Hook(ref ok, ref total, typeof(CommandProcessingSystem), nameof(CommandProcessingSystem.ExecuteTransferAllContainerLootItemsPlayerCommand),
                typeof(SimPatches), nameof(SimPatches.TakeAllCommand_Prefix), nameof(SimPatches.ChestScope_Postfix));
            Hook(ref ok, ref total, typeof(CommandProcessingSystem), nameof(CommandProcessingSystem.ExecuteTransferContainerLootItemPlayerCommand),
                typeof(SimPatches), nameof(SimPatches.TakeItemCommand_Prefix), nameof(SimPatches.ChestScope_Postfix));

            Log.Msg($"WickedSharedLoot v1.0.0 ready ({ok}/{total} hooks active).");
            if (ok < total)
                Log.Warning("Some hooks failed to attach. Check errors above.");
        }

        private static HashSet<NewInventoryItemSource> ParseSources(string text)
        {
            var set = new HashSet<NewInventoryItemSource>();
            if (string.IsNullOrWhiteSpace(text))
                return set;

            foreach (var raw in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var token = raw.Trim();
                if (Enum.TryParse<NewInventoryItemSource>(token, true, out var parsed))
                {
                    set.Add(parsed);
                }
                else
                {
                    Log.Warning($"ShareSources: '{token}' is not a valid NewInventoryItemSource, ignored.");
                }
            }
            return set;
        }

        private void Hook(ref int ok, ref int total, Type targetType, string methodName,
            Type patchType, string prefixName, string postfixName)
        {
            total++;
            try
            {
                MethodInfo target = AccessTools.DeclaredMethod(targetType, methodName)
                    ?? AccessTools.Method(targetType, methodName);
                if (target == null)
                    throw new MissingMethodException(targetType.FullName, methodName);

                HarmonyMethod prefix = string.IsNullOrEmpty(prefixName)
                    ? null
                    : new HarmonyMethod(AccessTools.Method(patchType, prefixName));
                HarmonyMethod postfix = string.IsNullOrEmpty(postfixName)
                    ? null
                    : new HarmonyMethod(AccessTools.Method(patchType, postfixName));

                HarmonyInstance.Patch(target, prefix, postfix);
                ok++;
                Log.Msg($"Hook OK: {targetType.Name}.{methodName}");
            }
            catch (Exception ex)
            {
                Log.Error($"Hook FAILED: {targetType.Name}.{methodName} -> {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    internal static class SimPatches
    {
        public static void NotifyItemAdded_Postfix(
            Frame f,
            EntityRef previousOwner,
            EntityRef owner,
            EntityRef instigator,
            ItemRef itemEntity,
            int count,
            NewInventoryItemSource source,
            bool suppressNotification)
        {
            Sharing.OnItemAdded(f, previousOwner, owner, itemEntity, count, source);
        }

        public static void AddGold_Postfix(
            Frame f,
            EntityRef heroRef,
            int gold,
            NewInventoryItemSource goldSource,
            bool suppressNotification)
        {
            Sharing.OnGoldAdded(f, heroRef, gold, goldSource);
        }

        public static void TransferToHero_Prefix(
            Frame f,
            EntityRef container,
            EntityRef hero,
            NewInventoryItemSource source,
            ref ChestScope __state)
        {
            __state = Sharing.BeginChest(f, hero, container, source, "WorldChest");
        }

        public static void TakeAllCommand_Prefix(
            Frame f,
            int playerIndex,
            TransferAllContainerLootItemsPlayerCommand command,
            ref ChestScope __state)
        {
            EntityRef hero = HeroOf(f, playerIndex);
            __state = Sharing.BeginChest(f, hero, command.Container, NewInventoryItemSource.WorldChest, "TakeAllChest");
        }

        public static void TakeItemCommand_Prefix(
            Frame f,
            int playerIndex,
            TransferContainerLootItemPlayerCommand command,
            ref ChestScope __state)
        {
            EntityRef container = command.Container;
            if (!container.IsValid && command.Item.IsValid)
                container = InventoryAPI.GetInventoryOwner(f, command.Item);
            EntityRef hero = HeroOf(f, playerIndex);
            __state = Sharing.BeginChest(f, hero, container, NewInventoryItemSource.WorldChest, "TakeItemChest");
        }

        public static void ChestScope_Postfix(Frame f, ChestScope __state)
        {
            Sharing.EndChest(f, __state);
        }

        private static EntityRef HeroOf(Frame f, int playerIndex)
        {
            PlayerRef playerRef = playerIndex;
            return f.GetPlayerHero(playerRef);
        }
    }

    internal class ChestScope
    {
        public EntityRef Hero;
        public int FrameNumber;
        public NewInventoryItemSource Source;
        public string Reason;
        public Dictionary<ulong, int> Before;
        public bool Notified;
    }

    internal static class Sharing
    {
        internal static HashSet<NewInventoryItemSource> Sources = new HashSet<NewInventoryItemSource>();

        private static bool _distributing;
        private static ChestScope _activeScope;
        private static DateTime _lastErrorLog = DateTime.MinValue;

        public static void OnItemAdded(
            Frame f,
            EntityRef previousOwner,
            EntityRef owner,
            ItemRef item,
            int count,
            NewInventoryItemSource source)
        {
            if (_distributing || f == null || count <= 0 || !item.IsValid)
                return;
            if (!Core.Enabled.Value || !Core.ShareItems.Value)
                return;
            if (!Sources.Contains(source))
                return;
            if (!owner.IsValid)
                return;

            try
            {
                var heroes = AllHeroes(f);
                if (heroes.Count <= 1 || !Contains(heroes, owner))
                    return;

                // Skip transfers from another player
                if (previousOwner.IsValid && Contains(heroes, previousOwner))
                    return;

                // Skip player-dropped bags to prevent drop-and-pickup duping
                if (Core.SkipDroppedBags.Value && previousOwner.IsValid && IsDroppedBag(f, previousOwner))
                    return;

                // Mark active chest scope as handled so EndChest doesn't double-distribute
                if (_activeScope != null && _activeScope.FrameNumber == f.Number && _activeScope.Hero == owner)
                    _activeScope.Notified = true;

                // Skip items the game already distributes natively to all players
                var itemData = ItemsAPI.GetItemData(f, item);
                if (itemData != null && itemData.DistributeWhenLooted)
                    return;

                var list = new List<(ItemRef, int)> { (item, count) };
                Distribute(f, owner, list, heroes, source, source.ToString());
            }
            catch (Exception ex)
            {
                LogError("OnItemAdded", ex);
            }
        }

        public static void OnGoldAdded(
            Frame f,
            EntityRef hero,
            int gold,
            NewInventoryItemSource source)
        {
            if (_distributing || f == null || gold <= 0 || !hero.IsValid)
                return;
            if (!Core.Enabled.Value || !Core.ShareGold.Value)
                return;
            if (!Sources.Contains(source))
                return;

            try
            {
                var heroes = AllHeroes(f);
                if (heroes.Count <= 1 || !Contains(heroes, hero))
                    return;

                bool suppress = !Core.NotifyReceivers.Value;
                _distributing = true;
                int recipients = 0;
                try
                {
                    foreach (var target in heroes)
                    {
                        if (target == hero)
                            continue;
                        InventoryAPI.AddGold(f, target, gold, source, suppress);
                        recipients++;
                    }
                }
                finally
                {
                    _distributing = false;
                }

                if (f.IsVerified && Core.LogShares.Value && recipients > 0)
                {
                    Core.Log.Msg($"[{source}] +{gold} gold shared to {recipients} player(s).");
                }
            }
            catch (Exception ex)
            {
                LogError("OnGoldAdded", ex);
            }
        }

        public static ChestScope BeginChest(
            Frame f,
            EntityRef hero,
            EntityRef container,
            NewInventoryItemSource source,
            string reason)
        {
            if (_distributing || f == null || !Core.Enabled.Value || !Core.ShareItems.Value)
                return null;
            if (_activeScope != null && _activeScope.FrameNumber == f.Number)
                return null;

            try
            {
                if (!hero.IsValid || !f.Exists(hero))
                    return null;
                if (container.IsValid && !IsChest(f, container))
                    return null;
                if (Core.SkipDroppedBags.Value && container.IsValid && IsDroppedBag(f, container))
                    return null;

                var heroes = AllHeroes(f);
                if (heroes.Count <= 1 || !Contains(heroes, hero))
                    return null;

                var scope = new ChestScope
                {
                    Hero = hero,
                    FrameNumber = f.Number,
                    Source = source,
                    Reason = reason,
                    Before = Snapshot(f, hero),
                    Notified = false
                };
                _activeScope = scope;
                return scope;
            }
            catch (Exception ex)
            {
                LogError("BeginChest", ex);
                return null;
            }
        }

        public static void EndChest(Frame f, ChestScope scope)
        {
            if (scope == null)
                return;
            if (_activeScope == scope)
                _activeScope = null;

            if (f == null || scope.Notified)
                return;

            try
            {
                var diff = Diff(f, scope);
                if (diff.Count == 0)
                    return;

                var heroes = AllHeroes(f);
                if (heroes.Count <= 1)
                    return;

                Distribute(f, scope.Hero, diff, heroes, scope.Source, scope.Reason + " (fallback)");
            }
            catch (Exception ex)
            {
                LogError("EndChest", ex);
            }
        }

        private static void Distribute(
            Frame f,
            EntityRef fromHero,
            List<(ItemRef item, int count)> items,
            List<EntityRef> heroes,
            NewInventoryItemSource source,
            string reason)
        {
            TransferFlags flags = TransferFlags.SkipDistributedLoot;
            if (!Core.NotifyReceivers.Value)
                flags |= TransferFlags.SuppressNotification;

            int invCount = 0;
            int chestCount = 0;
            int bagCount = 0;
            int failCount = 0;
            int recipients = 0;

            _distributing = true;
            try
            {
                foreach (var target in heroes)
                {
                    if (target == fromHero)
                        continue;
                    recipients++;

                    foreach (var (item, count) in items)
                    {
                        if (!item.IsValid || count <= 0)
                            continue;

                        // Double-check quest distributed flag in fallback path too
                        var itemData = ItemsAPI.GetItemData(f, item);
                        if (itemData != null && itemData.DistributeWhenLooted)
                            continue;

                        int res = GiveCopy(f, item, count, target, source, flags);
                        if (res == 1) invCount++;
                        else if (res == 2) chestCount++;
                        else if (res == 3) bagCount++;
                        else failCount++;
                    }
                }
            }
            finally
            {
                _distributing = false;
            }

            if (f.IsVerified && Core.LogShares.Value && recipients > 0)
            {
                Core.Log.Msg($"[{reason}] Shared {items.Count} item(s) to {recipients} player(s): {invCount} inv, {chestCount} chest, {bagCount} bag, {failCount} failed.");
            }
        }

        /// <returns>1=inventory, 2=house chest, 3=dropped bag, 0=failed</returns>
        private static int GiveCopy(
            Frame f,
            ItemRef sourceItem,
            int count,
            EntityRef targetHero,
            NewInventoryItemSource source,
            TransferFlags flags)
        {
            ItemDescription desc = BuildCopyDescription(f, sourceItem, count, source);
            if (desc == null || desc.IsDefault)
                return 0;

            // 1. Try direct placement into target hero's inventory
            var invResult = InventoryAPI.CreateInto(f, targetHero, ref desc, source, TransferFallback.AllOrNothing, flags);
            if (invResult.Status == TransferStatus.Complete || invResult.Moved > 0)
                return 1;

            // 2. If inventory is full, try player's house storage chests
            if (Core.OverflowToHouseChest.Value)
            {
                var chests = StorageChests(f, targetHero);
                foreach (var chest in chests)
                {
                    ItemDescription chestDesc = BuildCopyDescription(f, sourceItem, count, source);
                    if (chestDesc == null || chestDesc.IsDefault)
                        break;

                    var chestResult = InventoryAPI.CreateInto(
                        f, chest, ref chestDesc, source, TransferFallback.AllOrNothing,
                        TransferFlags.SkipDistributedLoot | TransferFlags.SuppressNotification);

                    if (chestResult.Status == TransferStatus.Complete || chestResult.Moved > 0)
                        return 2;
                }
            }

            // 3. Fallback: put in inventory or drop as bag at target hero's feet
            ItemDescription bagDesc = BuildCopyDescription(f, sourceItem, count, source);
            if (bagDesc == null || bagDesc.IsDefault)
                return 0;

            var bagResult = InventoryAPI.CreateInto(f, targetHero, ref bagDesc, source, TransferFallback.DropBag, flags);
            if (bagResult.Status == TransferStatus.Complete || bagResult.Status == TransferStatus.Partial || bagResult.Moved > 0)
                return bagResult.LastBagItem.IsValid ? 3 : 1;

            return 0;
        }

        private static ItemDescription BuildCopyDescription(
            Frame f,
            ItemRef sourceItem,
            int count,
            NewInventoryItemSource source)
        {
            try
            {
                ItemDescription orig = InventoryAPI.TryGetItemDescription(f, sourceItem);
                if (orig != null && !orig.IsDefault)
                {
                    ItemDescription copy = InventoryAPI.WithStackCount(ref orig, count);
                    copy.Inventory = new Il2CppSystem.Nullable<InventoryItemComponent>();
                    return copy;
                }
            }
            catch
            {
                // Fall through to simple creation
            }

            var data = ItemsAPI.GetItemData(f, sourceItem);
            if (data == null)
                return null;
            var rarity = ItemsAPI.GetRarity(f, sourceItem);
            return ItemsAPI.CreateDescription(f, data, count, rarity, source);
        }

        private static List<EntityRef> AllHeroes(Frame f)
        {
            var list = new List<EntityRef>();
            var enumerator = PlayerAPI.GetAllActivePlayers(f).GetEnumerator();
            while (enumerator.MoveNext())
            {
                EntityRef hero = f.GetPlayerHero(enumerator.Current);
                if (hero.IsValid && f.Exists(hero) && !Contains(list, hero))
                    list.Add(hero);
            }
            return list;
        }

        private static List<EntityRef> StorageChests(Frame f, EntityRef hero)
        {
            var ownItems = new HashSet<ulong>();
            var ownEnum = InventoryAPI.GetInventoryItems(f, hero, false, false).GetEnumerator();
            while (ownEnum.MoveNext())
            {
                ownItems.Add(ItemKey(ownEnum.Current.Entity));
            }

            var chests = new List<EntityRef>();
            var allEnum = InventoryAPI.GetInventoryItems(f, hero, false, true).GetEnumerator();
            while (allEnum.MoveNext())
            {
                ItemRef item = allEnum.Current.Entity;
                if (ownItems.Contains(ItemKey(item)))
                    continue;

                EntityRef owner = InventoryAPI.GetInventoryOwner(f, item);
                if (owner.IsValid && owner != hero && f.Exists(owner) && !Contains(chests, owner))
                    chests.Add(owner);
            }
            return chests;
        }

        private static Dictionary<ulong, int> Snapshot(Frame f, EntityRef hero)
        {
            var map = new Dictionary<ulong, int>();
            var enumerator = InventoryAPI.GetInventoryItems(f, hero, false, false).GetEnumerator();
            while (enumerator.MoveNext())
            {
                ItemRef item = enumerator.Current.Entity;
                map[ItemKey(item)] = ItemsAPI.GetCount(f, item);
            }
            return map;
        }

        private static List<(ItemRef, int)> Diff(Frame f, ChestScope scope)
        {
            var result = new List<(ItemRef, int)>();
            var enumerator = InventoryAPI.GetInventoryItems(f, scope.Hero, false, false).GetEnumerator();
            while (enumerator.MoveNext())
            {
                ItemRef item = enumerator.Current.Entity;
                int nowCount = ItemsAPI.GetCount(f, item);
                scope.Before.TryGetValue(ItemKey(item), out int prevCount);
                int delta = nowCount - prevCount;
                if (delta > 0)
                    result.Add((item, delta));
            }
            return result;
        }

        private static ulong ItemKey(ItemRef r) =>
            ((ulong)(uint)r.HandleVersion << 32) | (uint)r.HandleIndex;

        private static bool IsChest(Frame f, EntityRef e) =>
            f.Has<ContainerComponent>(e);

        private static bool IsDroppedBag(Frame f, EntityRef e) =>
            f.Has<DroppedItemBagComponent>(e);

        private static bool Contains(List<EntityRef> list, EntityRef target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target)
                    return true;
            }
            return false;
        }

        private static void LogError(string where, Exception ex)
        {
            var now = DateTime.UtcNow;
            if ((now - _lastErrorLog).TotalSeconds < 2.0)
                return;
            _lastErrorLog = now;
            Core.Log.Error($"[{where}] {ex}");
        }
    }
}
