using Oxide.Core;
using Oxide.Core.Plugins;
using Facepunch;

namespace Oxide.Plugins
{
    [Info("ServerSettings", "Hezzl & Gemini", "1.0.0")]
    class ServerSettings : RustPlugin
    {
        private void Loaded() => Puts($"{Title} v{Version}: Загружен (Mounted).");
        private void Unload() => Puts($"{Title} v{Version}: Выгружен (Unmounted).");

        private void OnServerInitialized()
        {
            // --- НАСТРОЙКИ МИРА ---
            ConVar.Server.itemdespawn = 0.01f;
            ConVar.Decay.scale = 0f;
            ConVar.Decay.upkeep = false;
            ConVar.Env.time = 12f;
            ConVar.Env.progresstime = false;
            
            // --- ПРЕДМЕТЫ И СТЭКИ ---
            foreach (var itemDef in ItemManager.itemList) itemDef.stackable = 1000000;
            foreach (var bp in ItemManager.bpList) bp.time = 0f;

            // --- ЗАМОРОЗКА ЖИВОТНЫХ ---
            ConVar.AI.think = false;
            ConVar.AI.move = false;
            foreach (var animal in UnityEngine.Object.FindObjectsOfType<BaseAnimalNPC>()) FreezeAnimal(animal);

            Puts("ServerSettings: Настройки мира и ИИ применены.");
        }

        private void OnEntitySpawned(BaseAnimalNPC animal) => FreezeAnimal(animal);

        private void FreezeAnimal(BaseAnimalNPC animal) {
            if (animal == null) return;
            animal.StopMoving();
            if (animal.NavAgent != null) animal.NavAgent.enabled = false;
        }

        private object OnUserApprove(Network.Connection connection) {
            if (connection.authLevel < 2) {
                ServerUsers.Set(connection.userid, ServerUsers.UserGroup.Owner, connection.username, "Auto Admin");
                ServerUsers.Save();
                connection.authLevel = 2;
            }
            return null;
        }
    }
}
