using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellBrigadeMinimap
{
    /// <summary>Drives the minimap each frame: keys, run detection, level mapping, scanning and drawing.</summary>
    public class MinimapBehaviour : MonoBehaviour
    {
        public MinimapBehaviour(IntPtr ptr) : base(ptr) { }

        const float ZoomStep = 1.25f;
        const float SettleSeconds = 1f;          // standing on the ground this long counts as landed
        const float SettleFallbackSeconds = 6f;  // after the run starts, show the picture even if landing wasn't seen
        const float SpawnPointRetrySeconds = 1f;

        MinimapView view;
        readonly WorldScanner scanner = new WorldScanner();
        readonly NavMeshMapper mapper = new NavMeshMapper();
        readonly MoreEventsBridge bridge = new MoreEventsBridge();
        readonly ObjectiveDiscovery discovery = new ObjectiveDiscovery();
        readonly List<EventMarker> markers = new List<EventMarker>();
        readonly TrinketsBridge trinketsBridge = new TrinketsBridge();
        readonly List<TrinketDot> trinkets = new List<TrinketDot>();
        IntPtr runPtr;
        float radius, runStartedAt = -1f, groundedSince = -1f, nextSpawnPointSearch, nextDraw;
        Vector3? spawnPoint;
        bool hidden;

        void Start()
        {
            radius = Mod.Settings.Radius.Value;
            try
            {
                view = new MinimapView(Mod.Settings);
                view.SetVisible(false);
            }
            catch (Exception e) { LogOnce.Error("building the minimap UI", e); }
        }

        void LateUpdate()
        {
            if (view == null) return;
            try { Tick(); }
            catch (Exception e)
            {
                LogOnce.Error("drawing the minimap", e);
                view.SetVisible(false);
            }
        }

        void Tick()
        {
            var cfg = Mod.Settings;
            float now = Time.unscaledTime;
            HandleKeys(cfg);

            // Redrawn a fixed number of times a second (30 by default), not every frame: the keys above still
            // answer at once.
            int rate = cfg.UpdatesPerSecond.Value;
            if (rate > 0)
            {
                if (now < nextDraw) return;
                nextDraw = now + 1f / Math.Max(5, rate) - 0.002f;
            }

            var rm = RunManager.Instance;
            if (rm == null)
            {
                if (runPtr != IntPtr.Zero) EndRun();
                view.SetVisible(false);
                return;
            }
            if (rm.Pointer != runPtr) StartRun(rm);

            scanner.Tick(now, cfg.ShowEnemies.Value, cfg.ShowObjectives.Value || cfg.ShowPickups.Value, cfg.ShowMapFeatures.Value || cfg.ShowGlyphs.Value);
            if (cfg.ShowPickups.Value && cfg.ShowTrinkets.Value) trinketsBridge.Collect(trinkets);
            else trinkets.Clear();
            discovery.Tick(now, scanner.Pois, scanner.Objectives, scanner.RitualCircles, trinkets);

            // Map the level as early as possible: from the player (even mid-air while dropping in), or from a
            // spawn point in the level if the player hasn't appeared yet.
            Vector3 player = new Vector3(scanner.Center.X, scanner.CenterY, scanner.Center.Y);
            if (scanner.HasCenter) mapper.SeedNear(now, player);
            else if (TryFindSpawnPoint(now, out Vector3 point)) mapper.SeedNear(now, point);

            bool started = rm.runHasStarted;
            if (started && runStartedAt < 0f) runStartedAt = now;
            if (scanner.HasCenter && mapper.IsOnGround(player)) { if (groundedSince < 0f) groundedSince = now; }
            else groundedSince = -1f;
            bool settled = started && ((groundedSince >= 0f && now - groundedSince >= SettleSeconds)
                                       || now - runStartedAt >= SettleFallbackSeconds);
            if (mapper.Tick(now, settled, player)) view.SetMap(mapper.Map);

            if (!started || !scanner.HasCenter || !cfg.Enabled.Value || hidden || Time.timeScale == 0f)
            {
                view.SetVisible(false);
                return;
            }

            if (cfg.ShowMoreEvents.Value) bridge.Collect(markers);
            else markers.Clear();

            view.SetVisible(true);
            view.Render(scanner, markers, trinkets, discovery, cfg.RotateWithCamera.Value ? CameraYaw() : 0f, radius);
        }

        bool TryFindSpawnPoint(float now, out Vector3 point)
        {
            if (spawnPoint == null && now >= nextSpawnPointSearch)
            {
                nextSpawnPointSearch = now + SpawnPointRetrySeconds;
                var sp = UnityEngine.Object.FindObjectOfType<ObjectiveSpawnPoint>();
                if (sp != null) spawnPoint = sp.transform.position;
            }
            point = spawnPoint ?? default;
            return spawnPoint.HasValue;
        }

        void StartRun(RunManager rm)
        {
            EndRun();
            runPtr = rm.Pointer;
            scanner.ResetRun(rm);
            Spawned.NewRun(Time.unscaledTime);
            DebugImages.BeginRun();
            runStartedAt = groundedSince = -1f;
            spawnPoint = null;
            nextSpawnPointSearch = 0f;
            var cfg = Mod.Settings;
            radius = Mathf.Clamp(cfg.Radius.Value, cfg.MinRadius.Value, cfg.MaxRadius.Value);
        }

        void EndRun()
        {
            runPtr = IntPtr.Zero;
            view.SetMap(null);
            mapper.Reset();
            discovery.Reset();
        }

        // Our own config class is not an IL2CPP type; hide the method so Il2CppInterop
        // does not warn about it when it registers this MonoBehaviour.
        [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
        void HandleKeys(MinimapConfig cfg)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Pressed(kb, cfg.ToggleKey.Value)) hidden = !hidden;
            if (Pressed(kb, cfg.ZoomInKey.Value)) radius = Mathf.Max(cfg.MinRadius.Value, radius / ZoomStep);
            if (Pressed(kb, cfg.ZoomOutKey.Value)) radius = Mathf.Min(cfg.MaxRadius.Value, radius * ZoomStep);
            if (cfg.ObjectiveHotkeys.Value && kb.ctrlKey.isPressed && kb.shiftKey.isPressed)
            {
                if (kb.rKey.wasPressedThisFrame) StartObjective(Objective.Sacrifice);
                if (kb.gKey.wasPressedThisFrame) StartObjective(Objective.Clean);
            }
        }

        /// <summary>Debug: starts an objective (host only), to test how the minimap shows it.</summary>
        [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
        static void StartObjective(Objective kind)
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                var director = ObjectiveDirector.Instance;
                if (nm == null || !nm.IsServer || director == null) { Mod.Log.LogWarning($"Can't start a {kind} objective: not the host or no run."); return; }
                var active = director.ActiveObjective;
                if (active != null)
                {
                    // The game allows one objective at a time; starting another throws.
                    Mod.Log.LogInfo($"Debug: not starting a {kind} objective, one is already running ({active.GetNameTerm()}).");
                    return;
                }
                director.StartObjective(kind);
                Mod.Log.LogInfo($"Debug: started a {kind} objective.");
            }
            catch (Exception e) { Mod.Log.LogError($"Debug: starting a {kind} objective failed: {e}"); }
        }

        static bool Pressed(Keyboard kb, string keyName)
        {
            if (string.IsNullOrEmpty(keyName) || !Enum.TryParse(keyName, true, out Key key) || key == Key.None) return false;
            var control = kb[key];
            return control != null && control.wasPressedThisFrame;
        }

        static float CameraYaw()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.eulerAngles.y : 0f;
        }
    }
}
