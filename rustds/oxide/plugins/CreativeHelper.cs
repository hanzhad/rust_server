using System;
using System.Collections.Generic;
using UnityEngine;
using Oxide.Core;
using Oxide.Core.Plugins;
using Facepunch;

namespace Oxide.Plugins
{
    [Info("CreativeHelper", "Server", "1.0.0")]
    class CreativeHelper : RustPlugin
    {
        private Dictionary<ulong, BuildingGrade.Enum> _autoUpgrade = new Dictionary<ulong, BuildingGrade.Enum>();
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

        // --- FREE BUILD AND UPGRADE ---
        private object OnStructureUpgrade(BuildingBlock block, BasePlayer player, BuildingGrade.Enum grade) => null;
        private object OnStructureRepair(BuildingBlock block, BasePlayer player) => null;
        private object CanAffordUpgrade(BuildingBlock block, BasePlayer player, BuildingGrade.Enum grade) => true;
        private object CanAffordBuild(BasePlayer player, Planner planner) => true;
        private object OnPayForPlacement(BasePlayer player, Planner planner, Construction component) => false;
        private object OnPayForUpgrade(BasePlayer player, BuildingBlock block, ConstructionGrade gradeTarget) => false;


        private void OnEntityBuilt(Planner planner, GameObject obj)
        {
            var player = planner?.GetOwnerPlayer();
            if (player == null) return;
            if (!_autoUpgrade.ContainsKey(player.userID)) return;
            var block = obj?.GetComponent<BuildingBlock>();
            if (block == null) return;
            var targetGrade = _autoUpgrade[player.userID];
            if (block.grade >= targetGrade) return;
            timer.Once(0.1f, () => {
                if (block == null || block.IsDestroyed) return;
                block.SetGrade(targetGrade);
                block.SetHealthToMax();
                block.UpdateSkin(true);
                block.UpdateSurroundingEntities();
                block.SendNetworkUpdateImmediate();
            });
        }

        private static string[] _gradeNames = { "Twigs", "Wood", "Stone", "Metal", "HQM" };

        [ChatCommand("up")]
        private void CmdAutoUp(BasePlayer player, string cmd, string[] args) {
            if (args.Length == 0) {
                if (_autoUpgrade.ContainsKey(player.userID)) {
                    _autoUpgrade.Remove(player.userID);
                    SendReply(player, "Auto-upgrade <color=#FF5555>OFF</color>");
                } else {
                    SendReply(player, "Usage: <color=#FFFF00>/up 1-4</color>  (1=Wood 2=Stone 3=Metal 4=HQM, 0=off)");
                }
                return;
            }
            string arg = args[0].ToLower();
            BuildingGrade.Enum grade;
            switch (arg) {
                case "0": case "off":
                    _autoUpgrade.Remove(player.userID);
                    SendReply(player, "Auto-upgrade <color=#FF5555>OFF</color>");
                    return;
                case "1": case "wood": grade = BuildingGrade.Enum.Wood; break;
                case "2": case "stone": grade = BuildingGrade.Enum.Stone; break;
                case "3": case "metal": grade = BuildingGrade.Enum.Metal; break;
                case "4": case "hqm": case "armored": grade = BuildingGrade.Enum.TopTier; break;
                default:
                    SendReply(player, "Usage: <color=#FFFF00>/up 1-4</color>  (1=Wood 2=Stone 3=Metal 4=HQM, 0=off)");
                    return;
            }
            _autoUpgrade[player.userID] = grade;
            SendReply(player, $"Auto-upgrade <color=#55FF55>ON</color> → <color=#FFFF00>{_gradeNames[(int)grade]}</color>");
        }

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

        [ChatCommand("tp")]
        private void CmdTp(BasePlayer player, string cmd, string[] args) {
            if (args.Length < 2) {
                SendReply(player, "Usage: /tp x z  or  /tp x y z");
                return;
            }
            float x, y, z;
            if (args.Length >= 3) {
                float.TryParse(args[0], out x);
                float.TryParse(args[1], out y);
                float.TryParse(args[2], out z);
            } else {
                float.TryParse(args[0], out x);
                float.TryParse(args[1], out z);
                y = TerrainMeta.HeightMap.GetHeight(new Vector3(x, 0, z)) + 1f;
            }
            player.Teleport(new Vector3(x, y, z));
            SendReply(player, $"Teleported to {x:F0}, {y:F0}, {z:F0}");
        }

        [ChatCommand("tpm")]
        private void CmdTpMarker(BasePlayer player) {
            var notes = player.State.pointsOfInterest;
            if (notes == null || notes.Count == 0) {
                SendReply(player, "Place a marker on map first (right click).");
                return;
            }
            var marker = notes[notes.Count - 1].worldPosition;
            float y = TerrainMeta.HeightMap.GetHeight(marker) + 1f;
            player.Teleport(new Vector3(marker.x, y, marker.z));
            SendReply(player, $"Teleported to marker: {marker.x:F0}, {y:F0}, {marker.z:F0}");
        }

        [ChatCommand("remove")]
        private void CmdRemove(BasePlayer player) {
            RaycastHit hit;
            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 10f)) {
                SendReply(player, "Nothing in sight.");
                return;
            }
            var entity = hit.GetEntity();
            if (entity == null) {
                SendReply(player, "No entity found.");
                return;
            }
            entity.Kill();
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

        private Dictionary<string, string> _spawnAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "mini", "assets/content/vehicles/minicopter/minicopter.entity.prefab" },
            { "scrap", "assets/content/vehicles/scrap heli carrier/scraptransporthelicopter.prefab" },
            { "attack", "assets/content/vehicles/attackhelicopter/attackhelicopter.entity.prefab" },
            { "boat", "assets/content/vehicles/boats/motorboat/motorboat.prefab" },
            { "rhib", "assets/content/vehicles/boats/rhib/rhib.prefab" },
            { "horse", "assets/rust.ai/agents/horse/horse.corpse.prefab" },
            { "car1", "assets/content/vehicles/modularcar/car_chassis_2module.entity.prefab" },
            { "car2", "assets/content/vehicles/modularcar/car_chassis_3module.entity.prefab" },
            { "car3", "assets/content/vehicles/modularcar/car_chassis_4module.entity.prefab" },
            { "sub1", "assets/content/vehicles/submarine/submarinesolo.entity.prefab" },
            { "sub2", "assets/content/vehicles/submarine/submarineduo.entity.prefab" },
            { "balloon", "assets/prefabs/deployable/hot air balloon/hotairballoon.prefab" },
            { "snowmobile", "assets/content/vehicles/snowmobiles/snowmobile.prefab" },
            { "tomaha", "assets/content/vehicles/snowmobiles/tomahasnowmobile.prefab" },
        };

        [ChatCommand("spawn")]
        private void CmdSpawn(BasePlayer player, string cmd, string[] args) {
            if (args.Length == 0) {
                string list = "<size=14><color=#55AAFF>Available:</color></size>\n";
                foreach (var kvp in _spawnAliases) list += $"<color=#FFFF00>{kvp.Key}</color>, ";
                SendReply(player, list.TrimEnd(',', ' '));
                return;
            }
            var name = args[0].ToLower();
            string prefab;
            if (!_spawnAliases.TryGetValue(name, out prefab)) {
                // Try as raw prefab path
                prefab = name;
            }
            var pos = player.transform.position + player.eyes.BodyForward() * 3f + Vector3.up * 1f;
            var entity = GameManager.server.CreateEntity(prefab, pos);
            if (entity == null) { SendReply(player, $"Unknown entity: {name}. Type /spawn for list."); return; }
            entity.Spawn();
            var spawnedEntity = entity;
            timer.Once(0.5f, () => {
                if (spawnedEntity == null || spawnedEntity.IsDestroyed) return;
                FillFuel(spawnedEntity);
            });
            SendReply(player, $"Spawned: {name}");
        }

        private void FillFuel(BaseEntity entity) {
            if (entity.children == null) return;
            bool fuelFilled = false;
            foreach (var child in entity.children) {
                if (child == null) continue;
                var storage = child as StorageContainer;
                if (storage == null) continue;
                Puts($"[Spawn Debug] child: {storage.ShortPrefabName}");
                if (storage.ShortPrefabName.Contains("fuel")) {
                    storage.inventory.Clear();
                    var fuel = ItemManager.CreateByName("lowgradefuel", 50000);
                    if (fuel != null) fuel.MoveToContainer(storage.inventory);
                    fuelFilled = true;
                } else {
                    // Fill any other storage (ammo etc)
                    storage.inventory.Clear();
                    var ammo = ItemManager.CreateByName("ammo.rocket.hv", 500);
                    if (ammo != null) ammo.MoveToContainer(storage.inventory);
                }
            }
            if (!fuelFilled) {
                var storage = entity.GetComponentInChildren<StorageContainer>();
                if (storage != null) {
                    var fuel = ItemManager.CreateByName("lowgradefuel", 50000);
                    if (fuel != null) fuel.MoveToContainer(storage.inventory);
                }
            }
        }

        [ChatCommand("restart")]
        private void CmdRestart(BasePlayer player) {
            PrintToChat("<color=#FF5555>Server restarting in 10 seconds! Saving...</color>");
            ConsoleSystem.Run(ConsoleSystem.Option.Server, "server.save");
            timer.Once(10f, () => {
                ConsoleSystem.Run(ConsoleSystem.Option.Server, "server.save");
                ConsoleSystem.Run(ConsoleSystem.Option.Server, "quit");
            });
        }

        [ChatCommand("stop")]
        private void CmdStop(BasePlayer player) {
            PrintToChat("<color=#FF5555>Server shutting down in 5 seconds! Saving...</color>");
            ConsoleSystem.Run(ConsoleSystem.Option.Server, "server.save");
            timer.Once(5f, () => {
                ConsoleSystem.Run(ConsoleSystem.Option.Server, "server.save");
                ConsoleSystem.Run(ConsoleSystem.Option.Server, "quit 0");
            });
        }

        [ChatCommand("chop")]
        private void CmdChop(BasePlayer player, string cmd, string[] args) {
            float radius = 50f;
            if (args.Length > 0) float.TryParse(args[0], out radius);
            radius = Mathf.Clamp(radius, 1f, 500f);
            var nearby = Pool.GetList<TreeEntity>();
            Vis.Entities(player.transform.position, radius, nearby);
            int count = nearby.Count;
            foreach (var tree in nearby) if (tree != null && !tree.IsDestroyed) tree.Kill();
            Pool.FreeList(ref nearby);
            SendReply(player, $"Chopped <color=#FFFF00>{count}</color> trees in <color=#FFFF00>{radius}m</color> radius.");
        }

        [ChatCommand("bags")]
        private void CmdBags(BasePlayer player) {
            int count = 0;
            foreach (var bag in UnityEngine.Object.FindObjectsOfType<SleepingBag>()) {
                if (bag == null || bag.IsDestroyed) continue;
                if (bag.OwnerID != player.userID) continue;
                bag.Kill();
                count++;
            }
            SendReply(player, $"Removed <color=#FFFF00>{count}</color> of your sleeping bags.");
        }

        [ChatCommand("help")]
        private void CmdHelp(BasePlayer player) => ShowHelp(player);

        private void ShowHelp(BasePlayer player) {
            if (player == null || !player.IsConnected) return;
            string msg = "<size=16><color=#55AAFF>Builder Help:</color></size>\n" +
                         "<color=#FFFF00>/day</color> - Set time to noon\n" +
                         "<color=#FFFF00>/clear</color> - Remove buildings in 20m radius\n" +
                         "<color=#FFFF00>/chop [radius]</color> - Chop all trees (default 50m)\n" +
                         "<color=#FFFF00>/bags</color> - Remove all your sleeping bags\n" +
                         "<color=#FFFF00>/kit</color> - Refill resources and stats\n" +
                         "<color=#FFFF00>/tp x z</color> - Teleport to coords\n" +
                         "<color=#FFFF00>/tpm</color> - Teleport to map marker\n" +
                         "<color=#FFFF00>/remove</color> - Delete entity you look at\n" +
                         "<color=#FFFF00>/down</color> - Downgrade block you look at\n" +
                         "<color=#FFFF00>/up 1-4</color> - Auto-upgrade (1=Wood 2=Stone 3=Metal 4=HQM 0=off)\n" +
                         "<color=#FFFF00>/cost</color> - Building/vehicle resource cost\n" +
                         "<color=#FFFF00>/resetspeed</color> - Reset max speed counter\n" +
                         "\n<size=14><color=#55AAFF>Binds (F1 console):</color></size>\n" +
                         "<color=#FFFF00>bind z noclip</color> - Fly mode\n" +
                         "<color=#FFFF00>bind c 'ent kill'</color> - Delete object\n" +
                         "\n<size=14><color=#55AAFF>Spawn (/spawn name):</color></size>\n" +
                         "<color=#FFFF00>mini</color> - Minicopter | <color=#FFFF00>scrap</color> - Scrap Heli | <color=#FFFF00>attack</color> - Attack Heli\n" +
                         "<color=#FFFF00>boat</color> - Motor Boat | <color=#FFFF00>rhib</color> - RHIB | <color=#FFFF00>horse</color> - Horse\n" +
                         "<color=#FFFF00>car1</color> - Car 2mod | <color=#FFFF00>car2</color> - Car 3mod | <color=#FFFF00>car3</color> - Car 4mod\n" +
                         "<color=#FFFF00>sub1</color> - Solo Sub | <color=#FFFF00>sub2</color> - Duo Sub\n" +
                         "<color=#FFFF00>balloon</color> - Hot Air Balloon | <color=#FFFF00>snowmobile</color> | <color=#FFFF00>tomaha</color>\n" +
                         "\n<color=#FFFF00>/restart</color> - Save and restart | <color=#FFFF00>/stop</color> - Shutdown";
            PrintToChat(player, msg);
        }
    }
}
