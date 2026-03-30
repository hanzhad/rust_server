using System;
using System.Collections.Generic;
using UnityEngine;
using Oxide.Core;
using Oxide.Game.Rust.Cui;

namespace Oxide.Plugins
{
    [Info("Speedometer", "Server", "1.0.0")]
    class Speedometer : RustPlugin
    {
        private const string UI_NAME = "Speedometer_HUD";
        private const float UPDATE_INTERVAL = 0.15f;

        private Dictionary<ulong, Vector3> _lastPos = new Dictionary<ulong, Vector3>();
        private Dictionary<ulong, float> _lastTime = new Dictionary<ulong, float>();
        private Dictionary<ulong, float> _smoothSpeed = new Dictionary<ulong, float>();
        private Dictionary<ulong, float> _maxSpeed = new Dictionary<ulong, float>();
        private Dictionary<ulong, float> _maxSpeedTime = new Dictionary<ulong, float>();
        private const float SMOOTH_FACTOR = 0.3f;
        private const float MAX_SPEED_WINDOW = 30f; // seconds
        private Timer _timer;

        private void OnServerInitialized()
        {
            _timer = timer.Every(UPDATE_INTERVAL, UpdateAllPlayers);
            Puts($"{Title} v{Version}: Started.");
        }

        private void Unload()
        {
            foreach (var player in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(player, UI_NAME);
            _lastPos.Clear();
            _lastTime.Clear();
        }

        [ChatCommand("resetspeed")]
        private void CmdResetSpeed(BasePlayer player)
        {
            _maxSpeed.Remove(player.userID);
            _maxSpeedTime.Remove(player.userID);
            SendReply(player, "Max speed reset.");
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            _lastPos.Remove(player.userID);
            _lastTime.Remove(player.userID);
            _smoothSpeed.Remove(player.userID);
            _maxSpeed.Remove(player.userID);
            _maxSpeedTime.Remove(player.userID);
        }

        private void UpdateAllPlayers()
        {
            float now = Time.realtimeSinceStartup;
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (player == null || !player.IsConnected) continue;

                // Use vehicle position when mounted, otherwise player position
                var mountedVehicle = player.GetMountedVehicle();
                Vector3 currentPos = mountedVehicle != null ? mountedVehicle.transform.position : player.transform.position;
                float rawSpeed = 0f;

                if (_lastPos.ContainsKey(player.userID))
                {
                    float dt = now - _lastTime[player.userID];
                    if (dt > 0.01f)
                    {
                        Vector3 delta = currentPos - _lastPos[player.userID];
                        delta.y = 0f;
                        rawSpeed = delta.magnitude / dt;
                    }
                }

                _lastPos[player.userID] = currentPos;
                _lastTime[player.userID] = now;

                // Smooth the speed to avoid jitter
                float prev = _smoothSpeed.ContainsKey(player.userID) ? _smoothSpeed[player.userID] : 0f;
                float speed = prev + (rawSpeed - prev) * SMOOTH_FACTOR;
                _smoothSpeed[player.userID] = speed;

                float kmh = speed * 3.6f;

                // Track max speed over last 60 seconds
                float maxKmh = 0f;
                if (_maxSpeed.ContainsKey(player.userID))
                {
                    // Reset if older than 60s
                    if (now - _maxSpeedTime[player.userID] > MAX_SPEED_WINDOW)
                    {
                        _maxSpeed[player.userID] = kmh;
                        _maxSpeedTime[player.userID] = now;
                    }
                    else if (kmh >= _maxSpeed[player.userID])
                    {
                        _maxSpeed[player.userID] = kmh;
                        _maxSpeedTime[player.userID] = now;
                    }
                    maxKmh = _maxSpeed[player.userID];
                }
                else
                {
                    _maxSpeed[player.userID] = kmh;
                    _maxSpeedTime[player.userID] = now;
                    maxKmh = kmh;
                }

                string vehicle = GetVehicleName(player);
                ShowUI(player, kmh, speed, maxKmh, vehicle);
            }
        }

        private string GetVehicleName(BasePlayer player)
        {
            var mounted = player.GetMountedVehicle();
            if (mounted == null) return null;

            string name = mounted.ShortPrefabName.ToLower();
            if (name.Contains("minicopter")) return "Minicopter";
            if (name.Contains("scraptransport")) return "Scrap Heli";
            if (name.Contains("attackhelicopter")) return "Attack Heli";
            if (name.Contains("motorboat")) return "Motorboat";
            if (name.Contains("rhib")) return "RHIB";
            if (name.Contains("rowboat")) return "Rowboat";
            if (name.Contains("submarinesolo")) return "Solo Sub";
            if (name.Contains("submarineduo")) return "Duo Sub";
            if (name.Contains("hotairballoon")) return "Balloon";
            if (name.Contains("snowmobile")) return "Snowmobile";
            if (name.Contains("tomaha")) return "Tomaha";
            if (name.Contains("horse")) return "Horse";
            if (name.Contains("car_chassis") || name.Contains("modularcar")) return "Car";
            return mounted.ShortPrefabName;
        }

        private void ShowUI(BasePlayer player, float kmh, float ms, float maxKmh, string vehicle)
        {
            CuiHelper.DestroyUi(player, UI_NAME);

            // Color based on speed
            string speedColor;
            if (kmh < 5f) speedColor = "0.6 0.6 0.6 1";        // grey - walking
            else if (kmh < 20f) speedColor = "1 1 1 1";          // white - running
            else if (kmh < 60f) speedColor = "0.3 0.85 1 1";     // blue - vehicle
            else if (kmh < 120f) speedColor = "1 0.85 0.2 1";    // yellow - fast
            else speedColor = "1 0.3 0.3 1";                      // red - very fast

            string speedText = $"{kmh:F0} km/h";
            string detailText = $"{ms:F1} m/s";
            if (vehicle != null) detailText = $"{vehicle} | {detailText}";
            string maxText = $"max: {maxKmh:F0} km/h";

            var elements = new CuiElementContainer();

            // Background panel - bottom center
            elements.Add(new CuiPanel
            {
                Image = { Color = "0 0 0 0.5" },
                RectTransform = {
                    AnchorMin = "0.44 0.20",
                    AnchorMax = "0.56 0.28"
                },
                CursorEnabled = false
            }, "Hud", UI_NAME);

            // Speed number
            elements.Add(new CuiLabel
            {
                Text = {
                    Text = speedText,
                    FontSize = 18,
                    Align = TextAnchor.MiddleCenter,
                    Color = speedColor
                },
                RectTransform = {
                    AnchorMin = "0 0.45",
                    AnchorMax = "1 1"
                }
            }, UI_NAME);

            // Detail line (m/s + vehicle name)
            elements.Add(new CuiLabel
            {
                Text = {
                    Text = detailText,
                    FontSize = 10,
                    Align = TextAnchor.MiddleCenter,
                    Color = "0.7 0.7 0.7 0.9"
                },
                RectTransform = {
                    AnchorMin = "0 0.22",
                    AnchorMax = "1 0.48"
                }
            }, UI_NAME);

            // Max speed line
            elements.Add(new CuiLabel
            {
                Text = {
                    Text = maxText,
                    FontSize = 9,
                    Align = TextAnchor.MiddleCenter,
                    Color = "1 0.6 0.2 0.8"
                },
                RectTransform = {
                    AnchorMin = "0 0",
                    AnchorMax = "1 0.25"
                }
            }, UI_NAME);

            CuiHelper.AddUi(player, elements);
        }
    }
}
