using System;
using UnityEngine;
using Oxide.Core;
using Oxide.Core.Plugins;
using Facepunch;

namespace Oxide.Plugins
{
    [Info("CreativeHelper", "Server", "1.0.0")]
    class CreativeHelper : RustPlugin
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

        private void OnServerInitialized()
        {
            // --- CREATIVE MODE ---
            ConVar.Creative.freeBuild = true;
            ConVar.Creative.freePlacement = true;
            ConVar.Creative.freeRepair = true;
            ConVar.Creative.unlimitedIo = true;
            
            timer.Repeat(300f, 0, () => {
                foreach (var player in BasePlayer.activePlayerList) ShowHelp(player);
            });
            Puts("CreativeHelper: Creative mode and helper tools activated.");
        }

        // --- БЕСПЛАТНАЯ СТРОЙКА И АПГРЕЙД ---
        private object OnStructureUpgrade(BuildingBlock block, BasePlayer player, BuildingGrade.Enum grade) => null;
        private object OnStructureRepair(BuildingBlock block, BasePlayer player) => null;
        private object CanAffordUpgrade(BuildingBlock block, BasePlayer player, BuildingGrade.Enum grade) => true;
        private object CanAffordBuild(BasePlayer player, Planner planner) => true;
        private object OnPayForPlacement(BasePlayer player, Planner planner, Construction component) => false;
        private object OnPayForUpgrade(BasePlayer player, BuildingBlock block, ConstructionGrade gradeTarget) => false;


        private void OnEntitySpawned(BaseNetworkable entity) {
            if (entity is BaseCorpse corpse) timer.Once(0.1f, () => corpse?.Kill());
            else if (entity is DroppedItemContainer container) timer.Once(0.1f, () => container?.Kill());
        }
        private void OnItemDropped(Item item, BaseEntity entity) { item?.Remove(); entity?.Kill(); }
        
        private void OnHammerHit(BasePlayer player, HitInfo info) {
            var entity = info?.HitEntity as BaseCombatEntity;
            if (entity != null) { entity.health = entity.MaxHealth(); entity.SendNetworkUpdate(); }
        }

        [ChatCommand("day")]
        private void CmdDay(BasePlayer player) { ConVar.Env.time = 12f; }

        [ChatCommand("clear")]
        private void CmdClear(BasePlayer player) {
            var nearby = Pool.GetList<BaseEntity>();
            Vis.Entities(player.transform.position, 20f, nearby);
            foreach (var entity in nearby) if (entity is BuildingBlock || entity is StorageContainer) entity.Kill();
            Pool.FreeList(ref nearby);
            SendReply(player, "Cleared.");
        }

        [ChatCommand("down")]
        private void CmdDowngrade(BasePlayer player) {
            RaycastHit hit;
            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 10f)) {
                SendReply(player, "Nothing in sight.");
                return;
            }
            var block = hit.GetEntity() as BuildingBlock;
            if (block == null) {
                SendReply(player, "Not a building block.");
                return;
            }
            if (block.grade == BuildingGrade.Enum.Twigs) {
                SendReply(player, "Already lowest grade.");
                return;
            }
            var newGrade = (BuildingGrade.Enum)((int)block.grade - 1);
            block.skinID = 0;
            block.SetGrade(newGrade);
            block.UpdateSkin(true);
            block.SetHealthToMax();
            block.UpdateSurroundingEntities();
            block.SendNetworkUpdateImmediate();
        }

        [ChatCommand("help")]
        private void CmdHelp(BasePlayer player) => ShowHelp(player);

        private void ShowHelp(BasePlayer player) {
            if (player == null || !player.IsConnected) return;
            string msg = "<size=16><color=#55AAFF>Builder Help:</color></size>\n" +
                         "<color=#FFFF00>/day</color> - Set time to noon\n" +
                         "<color=#FFFF00>/clear</color> - Remove buildings in 20m radius\n" +
                         "<color=#FFFF00>/kit</color> - Refill resources and stats\n" +
                         "\n<size=14><color=#55AAFF>Binds (F1 console):</color></size>\n" +
                         "<color=#FFFF00>bind z noclip</color> - Полёт\n" +
                         "<color=#FFFF00>bind x entity.deleteby looking</color> - Удаление объекта\n" +
                         "<color=#FFFF00>bind c chat.say /down</color> - Даунгрейд стены";
            PrintToChat(player, msg);
        }
    }
}
