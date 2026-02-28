using UnityEngine;
using Oxide.Core;
using Oxide.Core.Plugins;
using Facepunch;

namespace Oxide.Plugins
{
    [Info("CreativeHelper", "Hezzl & Gemini", "1.0.0")]
    class CreativeHelper : RustPlugin
    {
        private void Loaded() => Puts($"{Title} v{Version}: Загружен (Mounted).");
        private void Unload() => Puts($"{Title} v{Version}: Выгружен (Unmounted).");

        private void OnServerInitialized()
        {
            // --- CREATIVE MODE ---
            ConVar.Creative.freeBuild = true;
            ConVar.Creative.freePlacement = true;
            ConVar.Creative.freeRepair = true;
            ConVar.Creative.unlimitedIo = true;
            
            Puts("CreativeHelper: Режим креатива и инструменты помощи активированы.");
        }

        private void OnEntitySpawned(BaseCorpse corpse) => timer.Once(0.1f, () => corpse?.Kill());
        private void OnEntitySpawned(DroppedItemContainer container) => timer.Once(0.1f, () => container?.Kill());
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
            SendReply(player, "Очищено.");
        }

        [ChatCommand("help")]
        private void CmdHelp(BasePlayer player)
        {
            string msg = "<size=16><color=#55AAFF>Builder Help:</color></size>\n" +
                         "<color=#FFFF00>/day</color> - Установить полдень\n" +
                         "<color=#FFFF00>/clear</color> - Удалить постройки в радиусе 20м\n" +
                         "<color=#FFFF00>/kit</color> - Восстановить ресурсы и статы (из BuilderKit)\n" +
                         "<color=#AAAAAA>Админ-чит: в консоли (F1) напиши 'bind l noclip'</color>";
            PrintToChat(player, msg);
        }
    }
}
