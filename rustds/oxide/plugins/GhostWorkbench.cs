using System;
using System.Collections.Generic;
using Oxide.Core;

namespace Oxide.Plugins
{
    [Info("GhostWorkbench", "Server", "3.2.0")]
    class GhostWorkbench : RustPlugin
    {
        private void Loaded() {
            string msg = $"[{DateTime.Now:HH:mm:ss}] {Title} v{Version}: Mounted.";
            Puts(msg);
            PrintToChat(msg);
        }

        private Dictionary<ItemBlueprint, int> _originalLevels = new Dictionary<ItemBlueprint, int>();

        private void OnServerInitialized()
        {
            foreach (var bp in ItemManager.bpList) {
                _originalLevels[bp] = bp.workbenchLevelRequired;
                bp.workbenchLevelRequired = 0;
            }
            foreach (var player in BasePlayer.activePlayerList) ApplyFlag(player);
            timer.Repeat(1f, 0, () => {
                foreach (var player in BasePlayer.activePlayerList) ApplyFlag(player);
            });
            string msg = $"[{DateTime.Now:HH:mm:ss}] {Title} updated to v{Version}";
            Puts(msg);
            PrintToChat(msg);
        }

        private void Unload() {
            foreach (var kvp in _originalLevels)
                if (kvp.Key != null) kvp.Key.workbenchLevelRequired = kvp.Value;
            foreach (var player in BasePlayer.activePlayerList) {
                player.SetPlayerFlag(BasePlayer.PlayerFlags.Workbench3, false);
                player.SendNetworkUpdate();
            }
            string msg = $"[{DateTime.Now:HH:mm:ss}] {Title} v{Version}: Unmounted.";
            Puts(msg);
            PrintToChat(msg);
        }

        private void OnPlayerConnected(BasePlayer player) => timer.Once(3f, () => ApplyFlag(player));
        private void OnPlayerRespawned(BasePlayer player) => ApplyFlag(player);

        private void ApplyFlag(BasePlayer player) {
            if (player == null || !player.IsConnected) return;
            if (!player.HasPlayerFlag(BasePlayer.PlayerFlags.Workbench3)) {
                player.SetPlayerFlag(BasePlayer.PlayerFlags.Workbench3, true);
                player.SendNetworkUpdate();
            }
        }
    }
}
