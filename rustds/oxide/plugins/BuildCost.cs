using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using Facepunch;

namespace Oxide.Plugins
{
    [Info("BuildCost", "Server", "1.0.0")]
    class BuildCost : RustPlugin
    {
        private const string UI_NAME = "BuildCost_HUD";
        private HashSet<ulong> _activeUI = new HashSet<ulong>();
        private Dictionary<ulong, uint> _lastBuildingId = new Dictionary<ulong, uint>();
        private Timer _moveTimer;

        private void Loaded()
        {
            Puts($"{Title} v{Version}: Loaded.");
        }

        private void OnServerInitialized()
        {
            _moveTimer = timer.Every(2f, CheckPlayerMoved);
        }

        private void CheckPlayerMoved()
        {
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (!_activeUI.Contains(player.userID)) continue;

                uint currentId = 0;
                var building = GetPlayerBuilding(player);
                if (building != null && building.ID != 0)
                    currentId = building.ID;

                uint lastId = 0;
                _lastBuildingId.TryGetValue(player.userID, out lastId);

                if (currentId != lastId)
                {
                    _lastBuildingId[player.userID] = currentId;
                    if (currentId != 0)
                        ShowBuildingCost(player, building);
                    else
                    {
                        var vehicle = GetPlayerVehicle(player);
                        if (vehicle != null)
                            ShowEntityCost(player, vehicle);
                    }
                }
            }
        }

        private void Unload()
        {
            foreach (var player in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(player, UI_NAME);
            _activeUI.Clear();
            _lastBuildingId.Clear();
        }

        [ConsoleCommand("costui.close")]
        private void CmdCloseUI(ConsoleSystem.Arg arg)
        {
            var player = arg.Connection?.player as BasePlayer;
            if (player == null) return;
            CuiHelper.DestroyUi(player, UI_NAME);
            _activeUI.Remove(player.userID);
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            _activeUI.Remove(player.userID);
            _lastBuildingId.Remove(player.userID);
        }

        // --- Auto-refresh hooks ---
        private void OnEntityBuilt(Planner planner, GameObject obj) => RefreshNearby(planner?.GetOwnerPlayer());
        private void OnEntityKill(BaseNetworkable entity) => RefreshAllNearEntity(entity);
        private void OnStructureUpgrade(BuildingBlock block, BasePlayer player, BuildingGrade.Enum grade)
        {
            timer.Once(0.2f, () => RefreshPlayer(player));
        }
        private void OnItemPickedUp(Item item, BasePlayer player) => RefreshPlayer(player);
        private void OnEntityPickedUp(BasePlayer player, BaseEntity entity) => RefreshPlayer(player);

        private void RefreshPlayer(BasePlayer player)
        {
            if (player == null || !_activeUI.Contains(player.userID)) return;
            timer.Once(0.3f, () => {
                if (player == null || !player.IsConnected || !_activeUI.Contains(player.userID)) return;
                RefreshCost(player);
            });
        }

        private void RefreshNearby(BasePlayer player)
        {
            if (player == null) return;
            timer.Once(0.3f, () => {
                if (player == null || !player.IsConnected) return;
                if (_activeUI.Contains(player.userID)) RefreshCost(player);
            });
        }

        private void RefreshAllNearEntity(BaseNetworkable entity)
        {
            if (entity == null) return;
            var pos = entity.transform.position;
            timer.Once(0.3f, () => {
                foreach (var player in BasePlayer.activePlayerList)
                {
                    if (!_activeUI.Contains(player.userID)) continue;
                    if (Vector3.Distance(player.transform.position, pos) < 50f)
                        RefreshCost(player);
                }
            });
        }

        private void RefreshCost(BasePlayer player)
        {
            var building = GetPlayerBuilding(player);
            if (building != null) { ShowBuildingCost(player, building); return; }
            var vehicle = GetPlayerVehicle(player);
            if (vehicle != null) { ShowEntityCost(player, vehicle); return; }
        }

        [ChatCommand("cost")]
        private void CmdCost(BasePlayer player, string cmd, string[] args)
        {
            // Toggle off if already showing
            if (_activeUI.Contains(player.userID))
            {
                CuiHelper.DestroyUi(player, UI_NAME);
                _activeUI.Remove(player.userID);
                _lastBuildingId.Remove(player.userID);
                SendReply(player, "Cost panel closed.");
                return;
            }

            var building = GetPlayerBuilding(player);
            if (building != null)
            {
                _activeUI.Add(player.userID);
                ShowBuildingCost(player, building);
                return;
            }

            var vehicle = GetPlayerVehicle(player);
            if (vehicle != null)
            {
                _activeUI.Add(player.userID);
                ShowEntityCost(player, vehicle);
                return;
            }

            SendReply(player, "<color=#FF5555>You are not in a building or on a vehicle.</color>");
        }

        private BuildingManager.Building GetPlayerBuilding(BasePlayer player)
        {
            var priv = player.GetBuildingPrivilege();
            if (priv != null && priv.GetBuilding() != null)
                return priv.GetBuilding();

            var list = Pool.GetList<BuildingBlock>();
            Vis.Entities(player.transform.position, 5f, list);
            BuildingManager.Building result = null;
            float closest = float.MaxValue;
            foreach (var block in list)
            {
                if (block == null || block.IsDestroyed) continue;
                var b = block.GetBuilding();
                if (b == null) continue;
                float dist = Vector3.Distance(player.transform.position, block.transform.position);
                if (dist < closest) { closest = dist; result = b; }
            }
            Pool.FreeList(ref list);
            return result;
        }

        private BaseEntity GetPlayerVehicle(BasePlayer player)
        {
            if (player.GetMountedVehicle() != null)
                return player.GetMountedVehicle();

            var list = Pool.GetList<BaseEntity>();
            Vis.Entities(player.transform.position, 3f, list);
            BaseEntity found = null;
            float closest = float.MaxValue;
            foreach (var ent in list)
            {
                if (ent == null || ent.IsDestroyed) continue;
                if (ent is BaseVehicle || ent is BaseSubmarine || ent is HotAirBalloon)
                {
                    float dist = Vector3.Distance(player.transform.position, ent.transform.position);
                    if (dist < closest) { closest = dist; found = ent; }
                }
            }
            Pool.FreeList(ref list);
            return found;
        }

        // --- Resource color mapping ---
        private string GetResourceColor(string name)
        {
            string n = name.ToLower();
            if (n.Contains("wood")) return "0.65 0.45 0.2 1";
            if (n.Contains("stone")) return "0.6 0.6 0.6 1";
            if (n.Contains("metal") && n.Contains("frag")) return "0.5 0.55 0.65 1";
            if (n.Contains("high qual") || n.Contains("hqm")) return "0.85 0.7 0.3 1";
            if (n.Contains("scrap")) return "0.8 0.75 0.6 1";
            if (n.Contains("cloth")) return "0.4 0.7 0.4 1";
            if (n.Contains("leather")) return "0.55 0.35 0.2 1";
            if (n.Contains("low grade")) return "0.3 0.7 0.3 1";
            if (n.Contains("charcoal")) return "0.3 0.3 0.3 1";
            if (n.Contains("sulfur")) return "0.9 0.85 0.2 1";
            if (n.Contains("gun")) return "0.5 0.5 0.6 1";
            if (n.Contains("rope")) return "0.6 0.55 0.4 1";
            if (n.Contains("tarp")) return "0.3 0.5 0.3 1";
            if (n.Contains("pipe")) return "0.45 0.5 0.55 1";
            if (n.Contains("spring")) return "0.5 0.55 0.5 1";
            if (n.Contains("gear")) return "0.55 0.55 0.6 1";
            if (n.Contains("blade")) return "0.6 0.55 0.5 1";
            return "0.5 0.7 0.9 1";
        }

        private string GetBarBgColor(string name)
        {
            string n = name.ToLower();
            if (n.Contains("wood")) return "0.35 0.25 0.1 0.6";
            if (n.Contains("stone")) return "0.3 0.3 0.3 0.6";
            if (n.Contains("metal") && n.Contains("frag")) return "0.25 0.28 0.33 0.6";
            if (n.Contains("high qual") || n.Contains("hqm")) return "0.4 0.35 0.15 0.6";
            return "0.2 0.25 0.3 0.6";
        }

        // --- UI Drawing ---
        private void ShowCostUI(BasePlayer player, string title, string subtitle, Dictionary<string, int> costs, Dictionary<string, int> items)
        {
            CuiHelper.DestroyUi(player, UI_NAME);

            var sorted = costs.OrderByDescending(x => x.Value).ToList();
            int maxRes = sorted.Count > 0 ? sorted[0].Value : 1;
            int rowCount = sorted.Count + (items != null && items.Count > 0 ? 1 : 0) + 2; // title + subtitle + resources + items
            float panelHeight = Mathf.Clamp(0.04f * rowCount + 0.02f, 0.15f, 0.85f);
            float panelTop = 0.5f + panelHeight / 2f;
            float panelBot = 0.5f - panelHeight / 2f;

            var elements = new CuiElementContainer();

            // Main panel - right side
            elements.Add(new CuiPanel
            {
                Image = { Color = "0.05 0.05 0.08 0.85" },
                RectTransform = {
                    AnchorMin = $"0.82 {panelBot:F3}",
                    AnchorMax = $"0.995 {panelTop:F3}"
                },
                CursorEnabled = false
            }, "Hud", UI_NAME);

            float y = 1f;
            float rowH = 1f / rowCount;

            // Title
            y -= rowH;
            elements.Add(new CuiLabel
            {
                Text = {
                    Text = title,
                    FontSize = 14,
                    Align = TextAnchor.MiddleCenter,
                    Color = "0.35 0.7 1 1"
                },
                RectTransform = {
                    AnchorMin = $"0.02 {y:F4}",
                    AnchorMax = $"0.98 {y + rowH:F4}"
                }
            }, UI_NAME);

            // Subtitle
            y -= rowH;
            elements.Add(new CuiLabel
            {
                Text = {
                    Text = subtitle,
                    FontSize = 10,
                    Align = TextAnchor.MiddleCenter,
                    Color = "0.6 0.6 0.6 1"
                },
                RectTransform = {
                    AnchorMin = $"0.02 {y:F4}",
                    AnchorMax = $"0.98 {y + rowH:F4}"
                }
            }, UI_NAME);

            // Resource bars
            foreach (var kvp in sorted)
            {
                y -= rowH;
                float barWidth = (float)kvp.Value / maxRes;
                barWidth = Mathf.Clamp(barWidth, 0.05f, 1f);
                string barColor = GetResourceColor(kvp.Key);
                string bgColor = GetBarBgColor(kvp.Key);

                // Bar background
                elements.Add(new CuiPanel
                {
                    Image = { Color = bgColor },
                    RectTransform = {
                        AnchorMin = $"0.35 {y + rowH * 0.15f:F4}",
                        AnchorMax = $"0.96 {y + rowH * 0.85f:F4}"
                    }
                }, UI_NAME);

                // Filled bar
                float barRight = 0.35f + (0.96f - 0.35f) * barWidth;
                elements.Add(new CuiPanel
                {
                    Image = { Color = barColor },
                    RectTransform = {
                        AnchorMin = $"0.35 {y + rowH * 0.15f:F4}",
                        AnchorMax = $"{barRight:F4} {y + rowH * 0.85f:F4}"
                    }
                }, UI_NAME);

                // Resource name (left)
                elements.Add(new CuiLabel
                {
                    Text = {
                        Text = kvp.Key,
                        FontSize = 10,
                        Align = TextAnchor.MiddleRight,
                        Color = "0.9 0.9 0.9 1"
                    },
                    RectTransform = {
                        AnchorMin = $"0.02 {y:F4}",
                        AnchorMax = $"0.33 {y + rowH:F4}"
                    }
                }, UI_NAME);

                // Amount (on bar)
                elements.Add(new CuiLabel
                {
                    Text = {
                        Text = $"{kvp.Value:N0}",
                        FontSize = 10,
                        Align = TextAnchor.MiddleCenter,
                        Color = "1 1 1 1"
                    },
                    RectTransform = {
                        AnchorMin = $"0.35 {y:F4}",
                        AnchorMax = $"0.96 {y + rowH:F4}"
                    }
                }, UI_NAME);
            }

            // Items line
            if (items != null && items.Count > 0)
            {
                y -= rowH;
                string itemsText = string.Join(", ", items.OrderByDescending(x => x.Value).Select(x => $"{x.Key} x{x.Value}"));
                elements.Add(new CuiLabel
                {
                    Text = {
                        Text = itemsText,
                        FontSize = 8,
                        Align = TextAnchor.MiddleCenter,
                        Color = "0.5 0.8 0.5 0.9"
                    },
                    RectTransform = {
                        AnchorMin = $"0.02 {y:F4}",
                        AnchorMax = $"0.98 {y + rowH:F4}"
                    }
                }, UI_NAME);
            }

            CuiHelper.AddUi(player, elements);

            // Close button
            elements.Add(new CuiButton
            {
                Button = { Command = "costui.close", Color = "0.8 0.2 0.2 0.6" },
                Text = { Text = "X", FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                RectTransform = {
                    AnchorMin = "0.92 0.94",
                    AnchorMax = "0.98 0.99"
                }
            }, UI_NAME);
        }

        // --- Deployable helpers ---
        private void AddEntityCraftCost(BaseEntity ent, Dictionary<string, int> costs, Dictionary<string, int> itemCounts)
        {
            if (ent == null) return;
            string shortName = GetDeployableItemName(ent);
            if (shortName == null) return;

            string displayLabel = GetDisplayName(shortName);
            if (!itemCounts.ContainsKey(displayLabel)) itemCounts[displayLabel] = 0;
            itemCounts[displayLabel]++;

            var itemDef = ItemManager.FindItemDefinition(shortName);
            if (itemDef == null) return;
            var blueprint = itemDef.Blueprint;
            if (blueprint == null) return;

            foreach (var ingredient in blueprint.ingredients)
            {
                if (ingredient.itemDef == null) continue;
                string name = ingredient.itemDef.displayName.english;
                if (!costs.ContainsKey(name)) costs[name] = 0;
                costs[name] += (int)ingredient.amount;
            }
        }

        private string GetDeployableItemName(BaseEntity ent)
        {
            var deployable = ent.GetComponent<Deployable>();
            if (deployable != null)
            {
                var fullName = deployable.fullName;
                if (!string.IsNullOrEmpty(fullName))
                {
                    foreach (var def in ItemManager.GetItemDefinitions())
                    {
                        var mod = def.GetComponent<ItemModDeployable>();
                        if (mod != null && mod.entityPrefab != null &&
                            mod.entityPrefab.resourcePath == fullName)
                            return def.shortname;
                    }
                }
            }

            var directDef = ItemManager.FindItemDefinition(ent.ShortPrefabName);
            if (directDef != null) return directDef.shortname;

            var prefabMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "autoturret_deployed", "autoturret" },
                { "flameturret.deployed", "flameturret" },
                { "guntrap.deployed", "guntrap" },
                { "sam_site_turret_deployed", "samsite" },
                { "searchlight.deployed", "searchlight" },
                { "ceilinglight.deployed", "ceilinglight" },
                { "lantern.deployed", "lantern" },
                { "tunalight.deployed", "tunalight" },
                { "furnace", "furnace" },
                { "furnace.large", "furnace.large" },
                { "box.wooden.large", "box.wooden.large" },
                { "woodbox_deployed", "box.wooden" },
                { "locker.deployed", "locker" },
                { "door.hinged.toptier", "door.hinged.toptier" },
                { "door.hinged.metal", "door.hinged.metal" },
                { "door.hinged.wood", "door.hinged.wood" },
                { "door.double.hinged.toptier", "door.double.hinged.toptier" },
                { "door.double.hinged.metal", "door.double.hinged.metal" },
                { "door.double.hinged.wood", "door.double.hinged.wood" },
                { "wall.frame.garagedoor", "wall.frame.garagedoor" },
                { "shutter.metal.embrasure.a", "shutter.metal.embrasure.a" },
                { "shutter.metal.embrasure.b", "shutter.metal.embrasure.b" },
                { "wall.external.high", "wall.external.high" },
                { "wall.external.high.stone", "wall.external.high.stone" },
                { "gates.external.high.wood", "gates.external.high.wood" },
                { "gates.external.high.stone", "gates.external.high.stone" },
                { "workbench1.deployed", "workbench1" },
                { "workbench2.deployed", "workbench2" },
                { "workbench3.deployed", "workbench3" },
                { "repairbench_deployed", "repairbench" },
                { "researchtable_deployed", "researchtable" },
                { "mixingtable.deployed", "mixingtable" },
                { "refinery_small_deployed", "small.oil.refinery" },
                { "sleepingbag_leather_deployed", "sleepingbag" },
                { "bed_deployed", "bed" },
                { "rug.deployed", "rug" },
                { "rug.bear.deployed", "rug.bear" },
                { "shelves", "shelves" },
                { "fridge.deployed", "fridge" },
                { "bbq.deployed", "bbq" },
                { "water.purifier.deployed", "water.purifier" },
                { "electrical.combiner.deployed", "electrical.combiner" },
                { "electrical.splitter.deployed", "electric.splitter" },
                { "solarpanel.deployed", "solarpanel" },
                { "windmill", "generator.wind.scrap" },
                { "small_fuel_generator.deployed", "small.fuel.generator" },
                { "tesla_coil.deployed", "teslacoil" },
                { "cctv_deployed", "cctv.camera" },
                { "computerstation.deployed", "computerstation" },
                { "smart.alarm.deployed", "smart.alarm" },
                { "smart.switch.deployed", "smart.switch" },
                { "splitter.agricultural.deployed", "splitter.agricultural" },
                { "water.barrel.deployed", "water.barrel" },
            };

            string prefab = ent.ShortPrefabName;
            if (prefabMap.TryGetValue(prefab, out var mapped))
                return mapped;

            string stripped = prefab.Replace(".deployed", "").Replace("_deployed", "");
            directDef = ItemManager.FindItemDefinition(stripped);
            if (directDef != null) return directDef.shortname;

            return null;
        }

        private string GetDisplayName(string shortName)
        {
            var def = ItemManager.FindItemDefinition(shortName);
            if (def != null) return def.displayName.english;
            return shortName;
        }

        // --- Building cost ---
        private void ShowBuildingCost(BasePlayer player, BuildingManager.Building building)
        {
            var costs = new Dictionary<string, int>();
            int blockCount = 0;
            var gradeCount = new Dictionary<string, int>();

            if (building.buildingBlocks == null)
            {
                SendReply(player, "<color=#FF5555>Building has no blocks.</color>");
                return;
            }

            foreach (var block in building.buildingBlocks)
            {
                if (block == null || block.IsDestroyed) continue;
                blockCount++;

                string gradeName = block.grade.ToString();
                if (!gradeCount.ContainsKey(gradeName)) gradeCount[gradeName] = 0;
                gradeCount[gradeName]++;

                var buildCost = block.BuildCost();
                if (buildCost != null)
                {
                    foreach (var itemAmount in buildCost)
                    {
                        if (itemAmount.itemDef == null) continue;
                        string itemName = itemAmount.itemDef.displayName.english;
                        if (!costs.ContainsKey(itemName)) costs[itemName] = 0;
                        costs[itemName] += (int)itemAmount.amount;
                    }
                }
            }

            int deployCount = 0;
            var deployCosts = new Dictionary<string, int>();
            var deployItems = new Dictionary<string, int>();

            if (building.decayEntities != null)
            {
                foreach (var ent in building.decayEntities)
                {
                    if (ent == null || ent.IsDestroyed) continue;
                    if (ent is BuildingBlock) continue;
                    deployCount++;
                    AddEntityCraftCost(ent, deployCosts, deployItems);

                    if (ent.children != null)
                    {
                        foreach (var child in ent.children)
                        {
                            if (child == null || child.IsDestroyed) continue;
                            if (child is BasePlayer || child is BuildingBlock) continue;
                            deployCount++;
                            AddEntityCraftCost(child, deployCosts, deployItems);
                        }
                    }
                }
            }

            var scanned = new HashSet<ulong>();
            if (building.decayEntities != null)
                foreach (var d in building.decayEntities)
                    if (d != null && d.net != null) scanned.Add((ulong)d.net.ID.Value);

            foreach (var block in building.buildingBlocks)
            {
                if (block == null || block.children == null) continue;
                foreach (var child in block.children)
                {
                    if (child == null || child.IsDestroyed) continue;
                    if (child is BasePlayer || child is BuildingBlock) continue;
                    ulong netId = child.net != null ? (ulong)child.net.ID.Value : 0;
                    if (netId != 0 && !scanned.Add(netId)) continue;
                    deployCount++;
                    AddEntityCraftCost(child, deployCosts, deployItems);
                }
            }

            foreach (var kvp in deployCosts)
            {
                if (!costs.ContainsKey(kvp.Key)) costs[kvp.Key] = 0;
                costs[kvp.Key] += kvp.Value;
            }

            // Build subtitle
            string grades = string.Join(" ", gradeCount.OrderBy(x => x.Key).Select(x => $"{x.Key}: {x.Value}"));
            string subtitle = $"Blocks: {blockCount}  Deployables: {deployCount}\n{grades}";

            ShowCostUI(player, "BUILDING COST", subtitle, costs, deployItems);
        }

        // --- Vehicle/boat cost ---
        private void ShowEntityCost(BasePlayer player, BaseEntity entity)
        {
            var totalCosts = new Dictionary<string, int>();
            var attachItems = new Dictionary<string, int>();

            var itemDef = ItemManager.FindItemDefinition(entity.ShortPrefabName);
            if (itemDef != null && itemDef.Blueprint != null)
            {
                foreach (var ingredient in itemDef.Blueprint.ingredients)
                {
                    if (ingredient.itemDef == null) continue;
                    string name = ingredient.itemDef.displayName.english;
                    if (!totalCosts.ContainsKey(name)) totalCosts[name] = 0;
                    totalCosts[name] += (int)ingredient.amount;
                }
            }
            else
            {
                var knownCosts = GetKnownVehicleCost(entity);
                foreach (var kvp in knownCosts)
                {
                    if (!totalCosts.ContainsKey(kvp.Key)) totalCosts[kvp.Key] = 0;
                    totalCosts[kvp.Key] += kvp.Value;
                }
            }

            int attachCount = 0;
            if (entity.children != null)
            {
                foreach (var child in entity.children)
                {
                    if (child == null || child.IsDestroyed || child is BasePlayer) continue;
                    if (child is BaseVehicleModule)
                    {
                        AddModuleCost(child as BaseVehicleModule, totalCosts, attachItems);
                        attachCount++;
                        continue;
                    }
                    attachCount++;
                    AddEntityCraftCost(child, totalCosts, attachItems);

                    if (child.children != null)
                    {
                        foreach (var grandchild in child.children)
                        {
                            if (grandchild == null || grandchild.IsDestroyed || grandchild is BasePlayer) continue;
                            attachCount++;
                            AddEntityCraftCost(grandchild, totalCosts, attachItems);
                        }
                    }
                }
            }

            string subtitle = $"{entity.ShortPrefabName}";
            if (attachCount > 0) subtitle += $"  |  Attachments: {attachCount}";

            ShowCostUI(player, "VEHICLE COST", subtitle, totalCosts, attachItems);
        }

        private void AddModuleCost(BaseVehicleModule module, Dictionary<string, int> costs, Dictionary<string, int> itemCounts)
        {
            if (module == null) return;
            var assocItem = module.AssociatedItemDef;
            if (assocItem != null)
            {
                string label = assocItem.displayName.english;
                if (!itemCounts.ContainsKey(label)) itemCounts[label] = 0;
                itemCounts[label]++;

                var bp = assocItem.Blueprint;
                if (bp != null)
                {
                    foreach (var ingredient in bp.ingredients)
                    {
                        if (ingredient.itemDef == null) continue;
                        string name = ingredient.itemDef.displayName.english;
                        if (!costs.ContainsKey(name)) costs[name] = 0;
                        costs[name] += (int)ingredient.amount;
                    }
                }
            }
            else
            {
                string label = module.ShortPrefabName;
                if (!itemCounts.ContainsKey(label)) itemCounts[label] = 0;
                itemCounts[label]++;
            }

            if (module.children != null)
            {
                foreach (var child in module.children)
                {
                    if (child == null || child.IsDestroyed || child is BasePlayer) continue;
                    AddEntityCraftCost(child, costs, itemCounts);
                }
            }
        }

        private Dictionary<string, int> GetKnownVehicleCost(BaseEntity entity)
        {
            string name = entity.ShortPrefabName.ToLower();
            var costs = new Dictionary<string, int>();

            if (name.Contains("minicopter")) costs["Scrap"] = 750;
            else if (name.Contains("scraptransport")) costs["Scrap"] = 1250;
            else if (name.Contains("attackhelicopter")) costs["Scrap"] = 2500;
            else if (name.Contains("motorboat") || name.Contains("rowboat")) costs["Scrap"] = 250;
            else if (name.Contains("rhib")) costs["Scrap"] = 300;
            else if (name.Contains("hotairballoon")) costs["Scrap"] = 150;
            else if (name.Contains("submarine")) costs["Scrap"] = 200;
            else if (name.Contains("snowmobile") || name.Contains("tomaha")) costs["Scrap"] = 300;
            else if (name.Contains("car_chassis"))
            {
                if (name.Contains("2module")) costs["Scrap"] = 125;
                else if (name.Contains("3module")) costs["Scrap"] = 200;
                else if (name.Contains("4module")) costs["Scrap"] = 300;
            }

            return costs;
        }
    }
}
