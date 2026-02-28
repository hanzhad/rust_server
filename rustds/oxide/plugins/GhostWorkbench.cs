using System.Collections.Generic;
using UnityEngine;
using Oxide.Core;

namespace Oxide.Plugins
{
    [Info("GhostWorkbench", "Hezzl & Gemini", "1.0.0")]
    class GhostWorkbench : RustPlugin
    {
        private void Loaded() => Puts($"{Title} v{Version}: Загружен (Mounted).");

        private Dictionary<ulong, BaseEntity> _playerBenches = new Dictionary<ulong, BaseEntity>();
        private string _benchPrefab = "assets/prefabs/deployable/tier 3 workbench/workbench3.deployed.prefab";

        private void OnServerInitialized()
        {
            foreach (var player in BasePlayer.activePlayerList) SpawnBench(player);

            timer.Repeat(0.1f, 0, () => {
                foreach (var player in BasePlayer.activePlayerList) UpdateBench(player);
            });
            
            Puts("GhostWorkbench: Призрачные верстаки активированы.");
        }

        private void Unload() {
            Puts($"{Title} v{Version}: Выгружен (Unmounted).");
            foreach (var wb in _playerBenches.Values) if (wb != null) wb.Kill();
        }

        private void OnPlayerConnected(BasePlayer player) => timer.Once(3f, () => SpawnBench(player));

        private void SpawnBench(BasePlayer player) {
            if (player == null) return;
            if (_playerBenches.TryGetValue(player.userID, out BaseEntity oldWb)) if (oldWb != null) oldWb.Kill();

            var wb = GameManager.server.CreateEntity(_benchPrefab, player.transform.position, Quaternion.identity);
            if (wb != null) { 
                wb.limitNetworking = true;
                wb.Spawn();
                _playerBenches[player.userID] = wb; 
                player.SetPlayerFlag(BasePlayer.PlayerFlags.Workbench3, true);
            }
        }

        private void UpdateBench(BasePlayer player) {
            if (player == null || !player.IsConnected) return;
            if (_playerBenches.TryGetValue(player.userID, out BaseEntity wb)) {
                if (wb == null || wb.IsDestroyed) { SpawnBench(player); return; }
                wb.transform.position = player.transform.position - new Vector3(0, 2.0f, 0);
                wb.SendNetworkUpdate();
                player.SetPlayerFlag(BasePlayer.PlayerFlags.Workbench3, true);
            }
        }
    }
}
