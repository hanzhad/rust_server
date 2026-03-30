using System;
using Oxide.Core;

namespace Oxide.Plugins
{
    [Info("PlayerProtection", "Server", "1.0.0")]
    class PlayerProtection : RustPlugin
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

        private void OnPlayerConnected(BasePlayer player) => SetStats(player);
        private void OnPlayerRespawned(BasePlayer player) => SetStats(player);

        private void OnServerInitialized()
        {
            timer.Repeat(1f, 0, () => {
                foreach (var player in BasePlayer.activePlayerList) SetStats(player);
            });
            Puts("PlayerProtection: Player protection and god mode activated.");
        }

        private void SetStats(BasePlayer player) {
            if (player == null) return;
            bool dirty = false;
            if (player.health < 100f) { player.health = 100f; dirty = true; }
            if (player.metabolism.calories.value < 500f) { player.metabolism.calories.value = 500f; dirty = true; }
            if (player.metabolism.hydration.value < 500f) { player.metabolism.hydration.value = 500f; dirty = true; }
            if (player.metabolism.radiation_level.value > 0f) { player.metabolism.radiation_level.value = 0f; dirty = true; }
            if (dirty) player.SendNetworkUpdate();
        }

        private object OnRunPlayerMetabolism(PlayerMetabolism metabolism, BasePlayer player) => false;
        private object OnPlayerLanded(BasePlayer player) => true;

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info) {
            if (entity is BasePlayer player && !player.IsNpc && info != null && !info.damageTypes.Has(Rust.DamageType.Suicide)) return true;
            if (entity is BaseVehicle) return true;
            return null;
        }
    }
}
