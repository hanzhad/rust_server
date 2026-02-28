using System;
using System.Collections.Generic;
using Oxide.Core;

namespace Oxide.Plugins
{
    [Info("BuilderKit", "Server", "1.0.0")]
    class BuilderKit : RustPlugin
    {
        private void Loaded() {
            string msg = $"[{DateTime.Now:HH:mm:ss}] {Title} v{Version}: Mounted.";
            Puts(msg);
            PrintToChat(msg);
        }

        private void Unload() {
            string msg = $"[{DateTime.Now:HH:mm:ss}] {Title} v{Version}: Unmounted.";
            Puts(msg);
            PrintToChat(msg);
        }

        private HashSet<string> _cachedIngredients = new HashSet<string>();

        private void OnServerInitialized()
        {
            CacheIngredients();
            foreach (var player in BasePlayer.activePlayerList) GiveMegaKit(player);
            Puts("BuilderKit: Resources and blueprints ready.");
        }

        private void OnPlayerConnected(BasePlayer player) => timer.Once(3.5f, () => GiveMegaKit(player));
        private void OnPlayerRespawned(BasePlayer player) => timer.Once(1f, () => GiveMegaKit(player));

        [ChatCommand("kit")]
        private void CmdKit(BasePlayer player) => GiveMegaKit(player);

        private void CacheIngredients() {
            _cachedIngredients.Clear();
            foreach (var bp in ItemManager.bpList)
                foreach (var ing in bp.ingredients)
                    if (ing.itemDef != null) _cachedIngredients.Add(ing.itemDef.shortname);
            
            string[] extras = { "wood", "stones", "metal.fragments", "metal.refined", "high.quality.metal", "cloth", "lowgradefuel", "scrap" };
            foreach (var s in extras) _cachedIngredients.Add(s);

            // Все виды патронов
            foreach (var itemDef in ItemManager.itemList)
                if (itemDef.category == ItemCategory.Ammunition) _cachedIngredients.Add(itemDef.shortname);
        }

        private void GiveMegaKit(BasePlayer player) {
            if (player == null) return;
            player.inventory.Strip();
            player.inventory.containerMain.capacity = 40 + _cachedIngredients.Count;
            player.inventory.GiveItem(ItemManager.CreateByName("hammer", 1));
            player.inventory.GiveItem(ItemManager.CreateByName("building.planner", 1));
            player.inventory.GiveItem(ItemManageдорr.CreateByName("wiretool", 1));
            
            int currentSlot = 24; 
            foreach (string shortname in _cachedIngredients) {
                var item = ItemManager.CreateByName(shortname, 1000000);
                if (item != null) { 
                    item.MoveToContainer(player.inventory.containerMain, currentSlot); 
                    currentSlot++; 
                }
            }
            player.blueprints.UnlockAll();
            player.SendNetworkUpdate();
        }
    }
}
