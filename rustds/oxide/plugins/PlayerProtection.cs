using Oxide.Core;

namespace Oxide.Plugins
{
    [Info("PlayerProtection", "Hezzl & Gemini", "1.0.0")]
    class PlayerProtection : RustPlugin
    {
        private void Loaded() => Puts($"{Title} v{Version}: Загружен (Mounted).");
        private void Unload() => Puts($"{Title} v{Version}: Выгружен (Unmounted).");

        private void OnServerTick() {
            foreach (var player in BasePlayer.activePlayerList) {
                if (player == null) continue;
                player.health = 100f;
                player.metabolism.calories.value = 500f;
                player.metabolism.hydration.value = 500f;
                player.metabolism.radiation_level.value = 0f;
            }
        }

        private object OnRunPlayerMetabolism(PlayerMetabolism metabolism, BasePlayer player) => false;
        private object OnPlayerLanded(BasePlayer player) => true;
        
        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info) {
            if (entity is BasePlayer && info != null && !info.damageTypes.Has(Rust.DamageType.Suicide)) return true;
            return null;
        }

        private void OnServerInitialized()
        {
            Puts("PlayerProtection: Защита игроков и бессмертие активированы.");
        }
    }
}
