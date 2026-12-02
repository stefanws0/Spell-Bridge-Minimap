using System;
using System.Collections.Generic;
using System.Linq;
using SpellBrigadeMinimap.Core;
using Unity.Netcode;
using UnityEngine;
using NVec2 = System.Numerics.Vector2;

namespace SpellBrigadeMinimap
{
    internal struct PlayerDot
    {
        public NVec2 Pos;
        public Color Color;
        public bool Ghost;
    }

    internal struct EnemyDot
    {
        public NVec2 Pos;
        public EnemyRank Rank;
    }

    internal enum PoiKind { Objective, Boss, Downed, Danger, Pickup, Health }

    /// <summary>An enemy the game is pointing at from the screen edge, with its rank.</summary>
    internal struct PointedEnemy
    {
        public Transform Target;
        public EnemyRank Rank;
    }

    internal enum FeatureKind { Portal }

    /// <summary>Waiting its turn; the one the game lights next; lighting up; its effect is on.</summary>
    internal enum GlyphState { Idle, Next, Charging, Working }

    /// <summary>
    /// One of the swamp's glyphs (the game's ritual circles, <c>MagicCircle</c>): every location on the map, which one
    /// lights up next and when, and how long a lit one's effect has left.
    /// </summary>
    internal struct RitualCircleDot
    {
        public NVec2 Pos;
        public float Radius;
        public MagicCircleType Type;
        public GlyphState State;
        /// <summary>Seconds of effect left while working, or of charge left while charging (NaN if not known).</summary>
        public float TimeLeft;
        /// <summary>How long the effect (working) or the charge (charging) lasts in all (NaN if not known).</summary>
        public float Duration;
        /// <summary>For the next glyph: seconds until it lights up (NaN if not known).</summary>
        public float StartsIn;
        /// <summary>Its location: same on every player's game (its rounded position).</summary>
        public ulong Key;
        /// <summary>
        /// This location showing this kind, same on every player's game: what counts as found once someone has had
        /// the glyph (or its faint pre-glow) on screen, so its kind and colour show on the minimap.
        /// </summary>
        public ulong KindKey;
        /// <summary>Where it is in the world (for the on-screen check).</summary>
        public Vector3 World;
        /// <summary>The kind's colour as the game draws it (read from its materials), or null if not known.</summary>
        public Color? GameColor;
    }

    /// <summary>A fixed part of the level worth marking (a teleport portal).</summary>
    internal struct FeatureDot
    {
        public NVec2 Pos;
        public FeatureKind Kind;
        /// <summary>Open right now.</summary>
        public bool Active;
    }

    /// <summary>Ready to go off; building up or erupting; recharging.</summary>
    internal enum GeyserState { Ready, Erupting, Cooldown }

    internal struct GeyserDot
    {
        public NVec2 Pos;
        public GeyserState State;
    }

    /// <summary>A point of interest the game itself draws an off-screen pointer for.</summary>
    internal sealed class Poi
    {
        public Transform Target;
        public PoiKind Kind;
        /// <summary>Same on every player's game: the target's NetworkObject id, or its rounded position.</summary>
        public ulong Key;
        public Sprite Sprite;
        public Color Color;
        /// <summary>An order objective's mushroom (coloured by its state).</summary>
        public OrderObjectiveInteractable Pillar;
        /// <summary>The game is showing its pointer at this right now (at the screen edge, or over it on screen).</summary>
        public bool Shown;
        /// <summary>A white copy of the game's icon (with a dark edge), for objectives the minimap colours itself.</summary>
        public Sprite WhiteSprite;
        /// <summary>An order objective's pillar (a glyph on the swamp map): its place in the order, from 1; 0 if not known.</summary>
        public int OrderNumber;
        /// <summary>The pillar to light next.</summary>
        public bool NextInOrder;

        public bool ClampToEdge => Kind == PoiKind.Objective || Kind == PoiKind.Boss || Kind == PoiKind.Downed;
    }

    /// <summary>Collects what the minimap draws from the game's own registries.</summary>
    internal sealed class WorldScanner
    {
        const float EnemyInterval = 1f / 15f;
        const float PoiInterval = 0.2f;
        const float FeatureInterval = 1f;
        const int MaxEnemies = 1500;
        static readonly Color DefaultTeammate = new Color(0.3f, 0.85f, 1f, 1f);

        public bool HasCenter;
        public NVec2 Center;
        /// <summary>The local player's ground height, used to seed NavMesh mapping.</summary>
        public float CenterY;
        public NVec2 Facing = new NVec2(0f, 1f);
        public readonly List<PlayerDot> Players = new List<PlayerDot>();
        public readonly List<EnemyDot> Enemies = new List<EnemyDot>();
        public readonly List<Poi> Pois = new List<Poi>();
        public readonly List<FeatureDot> Features = new List<FeatureDot>();
        /// <summary>Where each tornado is right now (updated every frame; the list of tornadoes once a second).</summary>
        public readonly List<NVec2> Tornadoes = new List<NVec2>();
        readonly List<Transform> tornadoTransforms = new List<Transform>();
        /// <summary>Every geyser and its state right now (updated every frame).</summary>
        public readonly List<GeyserDot> Geysers = new List<GeyserDot>();
        /// <summary>The swamp's ritual circles that are charging or working right now (updated every frame).</summary>
        public readonly List<RitualCircleDot> RitualCircles = new List<RitualCircleDot>();
        /// <summary>Every ritual circle in the level, with when this game first saw its effect come on.</summary>
        readonly Dictionary<IntPtr, TrackedCircle> ritualCircles = new Dictionary<IntPtr, TrackedCircle>();

        sealed class TrackedCircle
        {
            public MagicCircle Circle;
            /// <summary>Its place in the controller's list (what <c>nextMagicCircleIndex</c> counts in), or -1.</summary>
            public int Index = -1;
            public float WorkingSince = -1f;
            /// <summary>When this game first saw it charging (its pre-glow), or -1.</summary>
            public float ChargingSince = -1f;
        }
        readonly Dictionary<IntPtr, TrackedGeyser> geysers = new Dictionary<IntPtr, TrackedGeyser>();
        int geyserLogs;

        sealed class TrackedGeyser
        {
            public GeyserController Controller;
            public NVec2 Pos;
            public bool WasTriggered;
            public float TriggeredAt = -1f;
            public float EruptSeconds, CycleSeconds;
        }

        readonly HashSet<int> eliteTypes = new HashSet<int>();
        float nextEnemyScan, nextPoiScan, nextFeatureScan;
        bool featuresLogged;

        /// <summary>The running objectives' pieces, zones, counts and hunt targets.</summary>
        public readonly ObjectivePieces Objectives = new ObjectivePieces();
        /// <summary>A log of what the game's screen pointers do (for checking in game).</summary>
        readonly PointerNotes notes = new PointerNotes();
        OrderObjective orderObjective;
        bool orderLogged;
        readonly HashSet<IntPtr> pillarsWithPointers = new HashSet<IntPtr>();
        readonly Dictionary<IntPtr, OrderObjectiveInteractable> pillarOfTarget = new Dictionary<IntPtr, OrderObjectiveInteractable>();
        Vector3 lastGhostPos;
        bool ghostPosValid;
        const float GhostTurnDistance = 0.02f;   // the ghost must move this far in a frame to turn the arrow

        /// <summary>Where the jellyfish (swamp event enemies) have left their damaging trail, right now.</summary>
        public readonly List<NVec2> TrailDots = new List<NVec2>();
        // The jellyfish aren't in Enemy.AllEnemies (they're their own event enemy), so they're looked up every
        // other second, as are their trails; their positions are read every enemy scan.
        readonly List<JellyfishEventEnemyController> jellyfish = new List<JellyfishEventEnemyController>();
        readonly List<JellyfishDamageTrail> jellyTrails = new List<JellyfishDamageTrail>();
        float nextJellyLookup;
        bool jellyLogged;

        /// <summary>Bosses right now (drawn as their own icon, not a dot).</summary>
        public readonly List<NVec2> Bosses = new List<NVec2>();
        /// <summary>Enemies the game points at from the screen edge right now (drawn by their rank's mark, pinned to the edge off the map).</summary>
        public readonly List<PointedEnemy> PointedEnemies = new List<PointedEnemy>();
        readonly Dictionary<IntPtr, Enemy> enemyOfTarget = new Dictionary<IntPtr, Enemy>();
        readonly Dictionary<IntPtr, bool> pieceObjectTargets = new Dictionary<IntPtr, bool>();
        EnemyRanker ranker = new EnemyRanker(3f, 8f, SwarmMinCount);
        readonly Dictionary<int, EnemyTypeInfo> typeInfo = new Dictionary<int, EnemyTypeInfo>();
        static readonly HashSet<int> loggedTypes = new HashSet<int>();
        readonly List<(Vector3 pos, EnemyTypeInfo info)> scanned = new List<(Vector3, EnemyTypeInfo)>();
        const int SwarmMinCount = 5;

        sealed class EnemyTypeInfo
        {
            public int Type;
            public float BaseHealth;
            public bool Boss, MiniBoss;
        }

        public void ResetRun(RunManager rm)
        {
            eliteTypes.Clear();
            Bosses.Clear();
            orderObjective = null;
            Objectives.Reset();
            GameIcons.Reset();
            GlyphColors.Reset();
            GlyphIcons.Reset();
            notes.Reset();
            orderLogged = false;
            orderNumbersLogged = false;
            circlesLogged = false;
            glyphLogs = 0;
            nextGlyphLog = 0f;
            pillarOfTarget.Clear();
            ghostPosValid = false;
            typeInfo.Clear();
            ranker = new EnemyRanker(Mod.Settings.BigEnemyHealth.Value, Mod.Settings.HeavyEnemyHealth.Value, SwarmMinCount);
            PointedEnemies.Clear();
            enemyOfTarget.Clear();
            jellyfish.Clear();
            jellyTrails.Clear();
            TrailDots.Clear();
            nextJellyLookup = 0f;
            jellyLogged = false;
            pieceObjectTargets.Clear();
            Players.Clear();
            Enemies.Clear();
            Pois.Clear();
            Features.Clear();
            Tornadoes.Clear();
            tornadoTransforms.Clear();
            Geysers.Clear();
            geysers.Clear();
            geyserLogs = 0;
            featuresLogged = false;
            nextEnemyScan = nextPoiScan = nextFeatureScan = 0f;
            nextGeyserLookup = nextPortalLookup = nextCircleLookup = 0f;
            geyserLookups = 0;
            portalOrchestrator = null;
            loosePortals.Clear();
            HasCenter = false;
            AddElites(rm.Configuration);
            AddElites(rm.verdantMeadowsConfiguration);
            AddElites(rm.frozenAncientsConfiguration);
            AddElites(rm.pyrestormPitConfiguration);
            AddElites(rm.astralPlanesConfiguration);
            AddElites(rm.swampConfiguration);
            ritualCircles.Clear();
            RitualCircles.Clear();
        }

        public void Tick(float now, bool wantEnemies, bool wantPois, bool wantFeatures)
        {
            ScanPlayers();

            if (!wantFeatures)
            {
                Features.Clear();
                Tornadoes.Clear();
                Geysers.Clear();
                RitualCircles.Clear();
            }
            else
            {
                if (now >= nextFeatureScan)
                {
                    nextFeatureScan = now + FeatureInterval;
                    ScanFeatures(now);
                }
                TrackTornadoes();
                TrackGeysers();
                TrackRitualCircles();
            }

            if (!wantEnemies)
            {
                Enemies.Clear();
                TrailDots.Clear();
            }
            else if (now >= nextEnemyScan)
            {
                nextEnemyScan = now + EnemyInterval;
                ScanEnemies();
            }

            if (!wantPois)
            {
                Pois.Clear();
                PointedEnemies.Clear();
            }
            else if (now >= nextPoiScan)
            {
                nextPoiScan = now + PoiInterval;
                ScanPois();
            }
        }

        void AddElites(RunConfiguration cfg)
        {
            try
            {
                if (cfg == null) return;
                var elites = cfg.EliteEnemies;
                if (elites == null) return;
                for (int i = 0; i < elites.Count; i++)
                {
                    var e = elites[i];
                    if (e == null) continue;
                    // The normal pool, and (since the Sinking Murk update) the pool used after the first cycle in Endless.
                    var weighted = e.weightedEnemies;
                    if (weighted != null)
                        for (int j = 0; j < weighted.Count; j++)
                            if (weighted[j] != null) eliteTypes.Add((int)weighted[j].Enemy);
                    var endless = e.weightedEnemiesAfterFirstCycle;
                    if (endless != null)
                        for (int j = 0; j < endless.Count; j++)
                            if (endless[j] != null) eliteTypes.Add((int)endless[j].Enemy);
                }
            }
            catch (Exception ex) { LogOnce.Error("reading elite enemy types", ex); }
        }

        void ScanPlayers()
        {
            Players.Clear();
            var mgr = GameplayPlayerManager.Instance;
            if (mgr == null)
            {
                HasCenter = false;
                return;
            }

            bool found = false;
            var alive = mgr.AlivePlayers;
            if (alive != null)
                for (int i = 0; i < alive.Count; i++)
                {
                    var p = alive[i];
                    if (p == null || !p.isActiveAndEnabled) continue;
                    Vector3 pos = p.GetPosition();
                    if (p.IsOwner)
                    {
                        found = true;
                        ghostPosValid = false;
                        Center = new NVec2(pos.x, pos.z);
                        CenterY = pos.y;
                        var vt = p.visualTransform;
                        Vector3 f = (vt != null ? vt : p.transform).forward;
                        if (f.x * f.x + f.z * f.z > 1e-4f) Facing = new NVec2(f.x, f.z);
                    }
                    else
                    {
                        Players.Add(new PlayerDot { Pos = new NVec2(pos.x, pos.z), Color = ColorOf(mgr, p.OwnerClientId) });
                    }
                }

            var ghosts = mgr.PlayerGhosts;
            if (ghosts != null)
                for (int i = 0; i < ghosts.Count; i++)
                {
                    var g = ghosts[i];
                    if (g == null || !g.isActiveAndEnabled) continue;
                    Vector3 pos = g.transform.position;
                    if (g.IsOwner)
                    {
                        if (!found)
                        {
                            found = true;
                            Center = new NVec2(pos.x, pos.z);
                            CenterY = pos.y;
                            // A ghost doesn't turn like the wizard does, so the arrow follows where it moves.
                            if (ghostPosValid)
                            {
                                float dx = pos.x - lastGhostPos.x, dz = pos.z - lastGhostPos.z;
                                if (dx * dx + dz * dz > GhostTurnDistance * GhostTurnDistance) Facing = new NVec2(dx, dz);
                            }
                            lastGhostPos = pos;
                            ghostPosValid = true;
                        }
                    }
                    else
                    {
                        Players.Add(new PlayerDot { Pos = new NVec2(pos.x, pos.z), Color = ColorOf(mgr, g.OwnerClientId), Ghost = true });
                    }
                }

            // While the local player is between "downed" and "ghost spawned", keep the last center.
            HasCenter = found || HasCenter;
        }

        static Color ColorOf(GameplayPlayerManager mgr, ulong clientId)
        {
            try
            {
                var info = mgr.GetPlayerDisplayInfo(clientId);
                if (info != null)
                {
                    Color c = info.Color;
                    c.a = 1f;
                    return c;
                }
            }
            catch (Exception ex) { LogOnce.Error("reading player colors", ex); }
            return DefaultTeammate;
        }

        /// <summary>
        /// Enemies with their rank: bosses (the game's own boss flag), mini-bosses (elite types, the Hydra's
        /// healers, the Hoarder), big (base health several times the swarm's) and small.
        /// </summary>
        void ScanEnemies()
        {
            Enemies.Clear();
            Bosses.Clear();
            var all = Enemy.AllEnemies;
            if (all == null) return;
            int n = Math.Min(all.Count, MaxEnemies);
            scanned.Clear();
            for (int i = 0; i < n; i++)
            {
                var e = all[i];
                if (e == null || !e.isActiveAndEnabled) continue;
                var info = InfoFor(e);
                ranker.Observe(info.Type, info.BaseHealth);
                scanned.Add((e.transform.position, info));
            }
            AddJellyfish();
            float swarmBefore = ranker.SwarmHealth;
            ranker.EndScan();
            if (ranker.SwarmHealth != swarmBefore)
                Mod.Log.LogInfo($"Swarm enemies have {ranker.SwarmHealth:0.#} base health; {Mod.Settings.BigEnemyHealth.Value:0.#}x that or more is drawn as a big enemy, {Mod.Settings.HeavyEnemyHealth.Value:0.#}x as a heavy one.");

            foreach (var (pos, info) in scanned)
            {
                var p = new NVec2(pos.x, pos.z);
                var rank = ranker.Rank(info.BaseHealth, info.Boss, info.MiniBoss);
                if (rank == EnemyRank.Boss) Bosses.Add(p);
                else Enemies.Add(new EnemyDot { Pos = p, Rank = rank });
            }
        }

        /// <summary>
        /// The swamp's jellyfish event: its jellyfish (ranked by their health like any enemy) and the trail each
        /// leaves behind.
        /// </summary>
        void AddJellyfish()
        {
            float now = Time.unscaledTime;
            if (now >= nextJellyLookup)
            {
                nextJellyLookup = now + 1f;
                // Noted as the game creates them (without the hooks: one search every two seconds each).
                try
                {
                    Spawned.Jellyfish.Active(now, 2f, jellyfish);
                    Spawned.JellyTrails.Active(now, 2f, jellyTrails);
                }
                catch (Exception e) { LogOnce.Error("finding the jellyfish", e); }
                if (!jellyLogged && jellyfish.Count > 0)
                {
                    jellyLogged = true;
                    Mod.Log.LogInfo($"Jellyfish event: {jellyfish.Count} jellyfish, {jellyTrails.Count} trails.");
                }
            }

            foreach (var j in jellyfish)
            {
                try
                {
                    if (j == null || !j.isActiveAndEnabled) continue;
                    var info = JellyfishInfo(j);
                    scanned.Add((j.transform.position, info));
                }
                catch { } // destroyed between lookups
            }

            TrailDots.Clear();
            foreach (var t in jellyTrails)
            {
                try
                {
                    if (t == null || !t.isActiveAndEnabled) continue;
                    var segments = t.Segments;
                    if (segments == null) continue;
                    for (int i = 0; i < segments.Count; i++)
                    {
                        var seg = segments[i];
                        if (seg == null || !seg.isActiveAndEnabled) continue;
                        Vector3 p = seg.transform.position;
                        TrailDots.Add(new NVec2(p.x, p.z));
                    }
                }
                catch { } // despawned between lookups
            }
        }

        EnemyTypeInfo JellyfishInfo(JellyfishEventEnemyController j)
        {
            int key = (int)EnemyType.Jellyfish;
            if (typeInfo.TryGetValue(key, out var info)) return info;
            info = new EnemyTypeInfo { Type = key };
            try
            {
                var hc = j.enemyHealthContainer;
                if (hc != null)
                {
                    info.BaseHealth = hc.maxHealth;
                    info.Boss = hc.isBoss;
                }
            }
            catch (Exception ex) { LogOnce.Error("reading a jellyfish's health", ex); }
            typeInfo[key] = info;
            if (loggedTypes.Add(key)) Mod.Log.LogInfo($"Enemy Jellyfish: base health {info.BaseHealth:0.#}.");
            return info;
        }

        EnemyTypeInfo InfoFor(Enemy e)
        {
            var type = e.EnemyType;
            int key = (int)type;
            if (typeInfo.TryGetValue(key, out var info)) return info;
            info = new EnemyTypeInfo { Type = key };
            try
            {
                var hc = e.GetComponent<EnemyHealthContainer>() ?? e.GetComponentInChildren<EnemyHealthContainer>();
                if (hc != null)
                {
                    info.BaseHealth = hc.maxHealth;
                    info.Boss = hc.isBoss;
                }
            }
            catch (Exception ex) { LogOnce.Error("reading an enemy's health", ex); }
            string name = type.ToString();
            info.MiniBoss = eliteTypes.Contains(key) || type == EnemyType.HydraHealer || type == EnemyType.Hoarder
                || name.StartsWith("Elite", StringComparison.Ordinal);
            typeInfo[key] = info;
            if (loggedTypes.Add(key))
                Mod.Log.LogInfo($"Enemy {name}: base health {info.BaseHealth:0.#}{(info.Boss ? ", boss" : "")}{(info.MiniBoss ? ", mini-boss" : "")}.");
            return info;
        }

        void ScanPois()
        {
            Pois.Clear();
            PointedEnemies.Clear();
            pillarsWithPointers.Clear();
            RefreshOrderObjective();
            float now = Time.unscaledTime;
            Objectives.Scan(now);
            var spm = ScreenPointerManager.Instance;
            notes.Setup(spm);
            var pointers = spm != null ? spm.activePointers : null;
            if (pointers != null)
                foreach (var kv in pointers)
                {
                    Transform target = kv.Key;
                    ScreenPointer sp = kv.Value;
                    if (target == null || sp == null) continue;
                    bool shown = IsShowing(sp);
                    if (!TryKind(sp.pointerType, out PoiKind kind))
                    {
                        notes.Observe(target, sp, shown, "a player (drawn as a teammate)", now);
                        continue;
                    }
                    Sprite icon = FirstIcon(sp, out Color iconColor);
                    if (kind == PoiKind.Objective) GameIcons.Offer(icon);
                    if (kind == PoiKind.Objective && Objectives.ClaimPointer(target, shown, icon))
                    {
                        notes.Observe(target, sp, shown, "an objective piece (drawn as its piece icon)", now);
                        continue;
                    }
                    if (kind == PoiKind.Objective && IsPieceObject(target))
                    {
                        // A piece whose objective the minimap hasn't picked up yet (it looks objectives up once a
                        // second): skip it rather than draw the game's icon for one moment.
                        notes.Observe(target, sp, shown, "an objective piece not listed yet (skipped)", now);
                        continue;
                    }
                    if (kind == PoiKind.Objective && Objectives.IsHuntTarget(target, shown))
                    {
                        notes.Observe(target, sp, shown, "a hunt target (drawn as the game's hunt icon)", now);
                        continue;
                    }
                    if ((kind == PoiKind.Danger || kind == PoiKind.Boss) && TryEnemyPointer(target, shown, out EnemyRank rank))
                    {
                        // The game's "!" (or boss pointer) on an ordinary enemy: the enemy's own mark shows it instead.
                        notes.Observe(target, sp, shown, $"an enemy ({rank}, drawn as its mark)", now);
                        continue;
                    }
                    notes.Observe(target, sp, shown, kind.ToString(), now);

                    var poi = new Poi
                    {
                        Target = target, Kind = kind, Key = KeyOf(target), Shown = shown,
                        Sprite = icon, Color = icon != null ? iconColor : Color.white,
                    };
                    // Objectives are drawn as a white copy of the game's icon, coloured by the minimap.
                    if (kind == PoiKind.Objective) poi.WhiteSprite = IconRecolor.White(icon, target);
                    if (kind == PoiKind.Objective && orderObjective != null)
                    {
                        var pillar = PillarOf(target);
                        if (pillar != null)
                        {
                            poi.Pillar = pillar;
                            pillarsWithPointers.Add(pillar.Pointer);
                        }
                    }
                    Pois.Add(poi);
                }

            // The order objective's mushrooms the game doesn't point at.
            try
            {
                var list = orderObjective != null ? orderObjective.interactableObjects : null;
                if (list != null)
                    for (int i = 0; i < list.Count; i++)
                    {
                        var pillar = list[i];
                        if (pillar == null || !pillar.isActiveAndEnabled || pillarsWithPointers.Contains(pillar.Pointer)) continue;
                        Pois.Add(new Poi
                        {
                            Target = pillar.transform, Kind = PoiKind.Objective, Color = Color.white,
                            Key = KeyOf(pillar.transform), Pillar = pillar,
                        });
                    }
            }
            catch (Exception e) { LogOnce.Error("reading the order objective's mushrooms", e); }

            try { NumberPillars(); }
            catch (Exception e) { LogOnce.Error("reading the order objective's order", e); }
        }

        readonly List<int> order = new List<int>();
        bool orderNumbersLogged;

        /// <summary>
        /// Gives each order-objective pillar (the swamp's glyphs) its place in the order, and marks the next one to
        /// light (see <see cref="OrderReader"/>).
        /// </summary>
        void NumberPillars()
        {
            if (orderObjective == null) return;
            var list = orderObjective.interactableObjects;
            if (list == null || list.Count == 0) return;
            if (!OrderReader.TryRead(orderObjective, order, out int position, out bool wholeOrder)) return;
            if (!orderNumbersLogged)
            {
                orderNumbersLogged = true;
                Mod.Log.LogInfo($"Order objective: {(wholeOrder ? "fixed order" : "random order")}, {order.Count} of {list.Count} places known, {position} lit.");
            }
            foreach (var poi in Pois)
            {
                if (poi.Pillar == null) continue;
                int index = IndexOf(list, poi.Pillar);
                if (index < 0) continue;
                int place = order.IndexOf(index);
                if (place < 0) continue;
                poi.OrderNumber = place + 1;
                poi.NextInOrder = wholeOrder && place == position;
            }
        }

        static int IndexOf(Il2CppSystem.Collections.Generic.List<OrderObjectiveInteractable> list, OrderObjectiveInteractable pillar)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Pointer == pillar.Pointer) return i;
            return -1;
        }

        /// <summary>The running order objective (looked up once a second); null if there is none or it despawned.</summary>
        void RefreshOrderObjective()
        {
            // Found by the objectives' own lookup (one search for every objective kind), not by a search of its own.
            orderObjective = Objectives.OrderInLevel;
            if (orderObjective != null && !orderLogged)
            {
                orderLogged = true;
                var list = orderObjective.interactableObjects;
                Mod.Log.LogInfo($"Order objective found with {(list != null ? list.Count : 0)} mushrooms.");
            }
            if (orderObjective == null) return;
            try { _ = orderObjective.transform; }
            catch { orderObjective = null; }
        }

        OrderObjectiveInteractable PillarOf(Transform target)
        {
            IntPtr key = target.Pointer;
            if (pillarOfTarget.TryGetValue(key, out var p)) return p;
            try { p = target.GetComponentInParent<OrderObjectiveInteractable>(); }
            catch { p = null; }
            pillarOfTarget[key] = p;
            return p;
        }

        // Looking something up by type walks every object in the level, so the lookups take turns: the fixed
        // pieces (geysers, portals, glyphs) one per feature scan, each every SlowLookupSeconds; tornadoes, which
        // blow in mid-run, every scan. What was found is kept and its state is read every scan as before.
        const float SlowLookupSeconds = 3f;
        const float GeyserRecheckSeconds = 45f;
        int geyserLookups;
        readonly List<Tornado> tornadoScratch = new List<Tornado>();
        readonly List<PortalOrchestrator> orchestratorScratch = new List<PortalOrchestrator>();
        readonly List<MagicCircleController> controllerScratch = new List<MagicCircleController>();
        float nextGeyserLookup, nextPortalLookup, nextCircleLookup;
        PortalOrchestrator portalOrchestrator;
        readonly List<Portal> loosePortals = new List<Portal>();
        readonly HashSet<IntPtr> seenScratch = new HashSet<IntPtr>();
        readonly List<IntPtr> goneScratch = new List<IntPtr>();

        /// <summary>Geysers (the ice map's traps) and teleport portals, with which portals are open.</summary>
        void ScanFeatures(float now)
        {
            Features.Clear();
            // Geysers have no creation hook, but they are part of the level: searched for a few times while it
            // loads, then only now and then.
            if (now >= nextGeyserLookup)
            {
                geyserLookups++;
                nextGeyserLookup = now + (geyserLookups <= 4 ? SlowLookupSeconds : GeyserRecheckSeconds);
                FindGeysers();
            }
            else if (now >= nextPortalLookup) { nextPortalLookup = now + SlowLookupSeconds; FindPortals(now); }
            else if (now >= nextCircleLookup) { nextCircleLookup = now + SlowLookupSeconds; FindRitualCircles(now); }
            int traps = geysers.Count;

            int portals = 0, open = 0;
            try
            {
                var list = portalOrchestrator != null ? portalOrchestrator.portals : null;
                var active = portalOrchestrator != null ? portalOrchestrator.activePortalIndices : null;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        var portal = list[i];
                        if (portal == null || !portal.gameObject.activeInHierarchy) continue;
                        bool isOpen = active != null && active.Contains(i) && !portal.isClosing;
                        AddPortal(portal, isOpen);
                    }
                }
                else
                {
                    for (int i = 0; i < loosePortals.Count; i++)
                        if (loosePortals[i] != null && loosePortals[i].gameObject.activeInHierarchy) AddPortal(loosePortals[i], true);
                }

                void AddPortal(Portal portal, bool isOpen)
                {
                    Vector3 p = portal.transform.position;
                    Features.Add(new FeatureDot { Pos = new NVec2(p.x, p.z), Kind = FeatureKind.Portal, Active = isOpen });
                    portals++;
                    if (isOpen) open++;
                }
            }
            catch (Exception e)
            {
                // destroyed since the last lookup: found again on the next one
                LogOnce.Error("reading teleport portals", e);
                portalOrchestrator = null;
                loosePortals.Clear();
                nextPortalLookup = 0f;
            }

            tornadoTransforms.Clear();
            try
            {
                Spawned.Tornadoes.Active(now, FeatureInterval, tornadoScratch);
                for (int i = 0; i < tornadoScratch.Count; i++) tornadoTransforms.Add(tornadoScratch[i].transform);
            }
            catch (Exception e) { LogOnce.Error("finding tornadoes", e); }

            if (!featuresLogged && (traps > 0 || portals > 0 || tornadoTransforms.Count > 0 || ritualCircles.Count > 0))
            {
                featuresLogged = true;
                Mod.Log.LogInfo($"Map features: {traps} geysers, {portals} portals ({open} open), {tornadoTransforms.Count} tornadoes, {ritualCircles.Count} ritual circles.");
            }
        }

        void FindGeysers()
        {
            try
            {
                // Geysers stay put; keep each one's eruption timing across scans.
                var found = UnityEngine.Object.FindObjectsOfType<GeyserController>();
                seenScratch.Clear();
                for (int i = 0; i < found.Length; i++)
                {
                    var g = found[i];
                    if (g == null || !g.isActiveAndEnabled) continue;
                    seenScratch.Add(g.Pointer);
                    if (geysers.ContainsKey(g.Pointer)) continue;
                    Vector3 p = g.transform.position;
                    float erupt = Math.Max(0f, g.buildUpTimeInSeconds) + Math.Max(0f, g.activeTimeInSeconds);
                    geysers[g.Pointer] = new TrackedGeyser
                    {
                        Controller = g,
                        Pos = new NVec2(p.x, p.z),
                        EruptSeconds = erupt,
                        CycleSeconds = erupt + Math.Max(0f, g.cooldownTimeInSeconds),
                    };
                    if (geysers.Count == 1)
                        Mod.Log.LogInfo($"Geyser timing: build-up {g.buildUpTimeInSeconds:0.##} s, active {g.activeTimeInSeconds:0.##} s, cooldown {g.cooldownTimeInSeconds:0.##} s.");
                }
                goneScratch.Clear();
                foreach (var key in geysers.Keys) if (!seenScratch.Contains(key)) goneScratch.Add(key);
                for (int i = 0; i < goneScratch.Count; i++) geysers.Remove(goneScratch[i]);
            }
            catch (Exception e) { LogOnce.Error("finding geysers", e); }
        }

        void FindPortals(float now)
        {
            try
            {
                // The orchestrator is kept for as long as it lives; without one, the loose portals in the level.
                if (portalOrchestrator != null) return;
                Spawned.PortalOrchestrators.Active(now, SlowLookupSeconds, orchestratorScratch);
                portalOrchestrator = orchestratorScratch.Count > 0 ? orchestratorScratch[0] : null;
                loosePortals.Clear();
                if (portalOrchestrator != null) return;
                Spawned.Portals.Active(now, SlowLookupSeconds, loosePortals);
            }
            catch (Exception e) { LogOnce.Error("finding teleport portals", e); }
        }

        void FindRitualCircles(float now)
        {
            try
            {
                // The swamp's glyphs (ritual circles): they stay put, and the controller lights them one after
                // another, picking the next one at random. Its list has every one, lit or not.
                // The swamp has several controllers, each with its own glyphs.
                var seen = seenScratch;
                seen.Clear();
                Spawned.CircleControllers.Active(now, SlowLookupSeconds, controllerScratch);
                var controllers = controllerScratch;
                for (int k = 0; k < controllers.Count; k++)
                {
                    var list = controllers[k] != null ? controllers[k].magicCircles : null;
                    if (list != null)
                        for (int i = 0; i < list.Count; i++) Track(list[i], k * 100 + i);
                }
                // Also every glyph in the scene the controller's list doesn't hold (in case it holds templates).
                var found = Spawned.Circles.All(now, SlowLookupSeconds);
                for (int i = 0; i < found.Count; i++)
                {
                    bool active;
                    try { active = found[i].isActiveAndEnabled; }
                    catch { continue; }
                    if (active && !seen.Contains(found[i].Pointer)) Track(found[i], -1);
                }
                goneScratch.Clear();
                foreach (var key in ritualCircles.Keys) if (!seen.Contains(key)) goneScratch.Add(key);
                for (int i = 0; i < goneScratch.Count; i++) ritualCircles.Remove(goneScratch[i]);

                void Track(MagicCircle c, int index)
                {
                    // Prefabs and other assets aren't in a scene: they're not on the map.
                    if (c == null || !c.gameObject.scene.IsValid()) return;
                    seen.Add(c.Pointer);
                    if (!ritualCircles.TryGetValue(c.Pointer, out var t))
                        ritualCircles[c.Pointer] = t = new TrackedCircle { Circle = c };
                    t.Index = index;
                }
            }
            catch (Exception e) { LogOnce.Error("finding ritual circles", e); }
        }

        /// <summary>
        /// A geyser goes off when someone steps on it: the game sets isTriggered and runs build-up, eruption and
        /// cooldown for the times on the controller, on every player's game. The state is timed from the moment
        /// isTriggered turns on; it counts as recharging for as long as isTriggered stays on after the eruption.
        /// </summary>
        void TrackGeysers()
        {
            Geysers.Clear();
            float now = Time.time;
            foreach (var g in geysers.Values)
            {
                try
                {
                    if (g.Controller == null) continue;
                    bool triggered = g.Controller.isTriggered;
                    float since = g.TriggeredAt < 0f ? float.MaxValue : now - g.TriggeredAt;
                    if (triggered && !g.WasTriggered && since >= g.CycleSeconds)
                    {
                        g.TriggeredAt = now;
                        since = 0f;
                        if (geyserLogs++ < 4) Mod.Log.LogInfo($"Geyser at {g.Pos.X:0},{g.Pos.Y:0} went off.");
                    }
                    else if (!triggered && g.WasTriggered && geyserLogs++ < 8)
                        Mod.Log.LogInfo($"Geyser at {g.Pos.X:0},{g.Pos.Y:0} reset after {since:0.0} s.");
                    g.WasTriggered = triggered;

                    var state = since < g.EruptSeconds ? GeyserState.Erupting
                              : since < g.CycleSeconds || triggered ? GeyserState.Cooldown
                              : GeyserState.Ready;
                    Geysers.Add(new GeyserDot { Pos = g.Pos, State = state });
                }
                catch { } // destroyed between scans
            }
        }

        /// <summary>
        /// Every glyph (ritual circle) and its state: working (<c>isApplyingEffect</c>), charging (switched on, effect
        /// not on yet), next (the controller's <c>nextMagicCircleIndex</c>, lighting at <c>nextMagicCircleSharedTime</c>
        /// on the network clock) or idle. A working glyph's time left is counted from when this game first saw its
        /// effect come on, for the configuration's effect duration.
        /// </summary>
        void TrackRitualCircles()
        {
            RitualCircles.Clear();
            if (ritualCircles.Count == 0) return;
            float now = Time.time;

            int enabled = 0;
            foreach (var t in ritualCircles.Values)
            {
                try
                {
                    var c = t.Circle;
                    if (c == null) continue;
                    bool on = c.isActiveAndEnabled && !c.isDespawning;
                    bool working = on && c.isApplyingEffect;
                    if (!working) t.WorkingSince = -1f;
                    else if (t.WorkingSince < 0f) t.WorkingSince = now;
                    if (on && !working) enabled++;
                    float left = float.NaN, duration = float.NaN;
                    var cfg = c.magicCircleConfiguration;
                    bool charging = on && !working;
                    if (!charging) t.ChargingSince = -1f;
                    else if (t.ChargingSince < 0f) t.ChargingSince = now;
                    if (working && cfg != null && cfg.MagicCircleEffectActiveDuration > 0f)
                    {
                        duration = cfg.MagicCircleEffectActiveDuration;
                        left = duration - (now - t.WorkingSince);
                    }
                    else if (charging && c.chargeTime > 0f)
                    {
                        duration = c.chargeTime;
                        left = duration - (now - t.ChargingSince);
                    }
                    var state = working ? GlyphState.Working : on ? GlyphState.Charging : GlyphState.Idle;
                    Vector3 p = GlyphCenter(c);
                    RitualCircles.Add(new RitualCircleDot
                    {
                        Pos = new NVec2(p.x, p.z), Radius = c.CalculateWorldRadius(), Type = c.magicCircleType,
                        State = state, TimeLeft = left, Duration = duration, Key = KeyOfPosition(p), World = p,
                        KindKey = KindKeyOf(KeyOfPosition(p), c.magicCircleType),
                        GameColor = on ? GlyphColors.Of(c) : null,
                        StartsIn = float.NaN,
                    });
                }
                catch { } // destroyed between scans
            }
            // If every glyph that isn't working reads as switched on, they're simply all enabled while they wait:
            // none of them is charging.
            if (enabled > 1 && enabled >= ritualCircles.Count - 1)
                for (int i = 0; i < RitualCircles.Count; i++)
                {
                    var d = RitualCircles[i];
                    if (d.State != GlyphState.Charging) continue;
                    d.State = GlyphState.Idle;
                    RitualCircles[i] = d;
                }
            MergeGlyphSpots();
            if (!circlesLogged)
            {
                circlesLogged = true;
                Mod.Log.LogInfo($"Glyphs: {ritualCircles.Count} in the level at {RitualCircles.Count} spots, {enabled} switched on and not working.");
            }
            LogGlyphDetails(now);
        }

        const float SameSpot = 3f;   // world units: glyphs closer than this are one spot

        /// <summary>
        /// Each glyph spot holds one glyph of every kind on top of each other (7 per spot), only one of them lit at a
        /// time. Keeps one per spot: the lit one (working before charging), else a single empty one, all with the
        /// spot's key so the empty glyph and the lit one count as the same place.
        /// </summary>
        /// <summary>A glyph spot showing one kind: what counts as found for that kind there.</summary>
        internal static ulong KindKeyOf(ulong spot, MagicCircleType type) => spot | (((ulong)((int)type + 1) & 0x7F) << 56);

        void MergeGlyphSpots()
        {
            for (int i = 0; i < RitualCircles.Count; i++)
            {
                for (int j = RitualCircles.Count - 1; j > i; j--)
                {
                    var a = RitualCircles[i];
                    var b = RitualCircles[j];
                    if (NVec2.DistanceSquared(a.Pos, b.Pos) > SameSpot * SameSpot) continue;
                    var keep = b.State > a.State ? b : a;
                    keep.Key = Math.Min(a.Key, b.Key);
                    RitualCircles[i] = keep;
                    RitualCircles.RemoveAt(j);
                }
            }
            // A spot's kind keys hang off the spot's key, so they're the same whichever circle of the stack shows.
            for (int i = 0; i < RitualCircles.Count; i++)
            {
                var d = RitualCircles[i];
                d.KindKey = KindKeyOf(d.Key, d.Type);
                RitualCircles[i] = d;
            }
        }

        float nextGlyphLog;
        int glyphLogs;
        const int MaxGlyphLogs = 15;

        /// <summary>
        /// Every 10 seconds (15 times a run): each glyph's raw state, for checking the glyph layer against the game.
        /// </summary>
        void LogGlyphDetails(float now)
        {
            if (glyphLogs >= MaxGlyphLogs || now < nextGlyphLog) return;
            nextGlyphLog = now + 10f;
            glyphLogs++;
            try
            {
                double server = double.NaN;
                var nm = NetworkManager.Singleton;
                if (nm != null) server = nm.ServerTime.Time;
                var sb = new System.Text.StringBuilder();
                sb.Append($"Glyph check {glyphLogs}: time {now:0.0}, server {server:0.0}, you at {Center.X:0},{Center.Y:0}.");
                foreach (var t in ritualCircles.Values)
                {
                    var c = t.Circle;
                    if (c == null) continue;
                    Vector3 p = c.transform.position, centre = GlyphCenter(c);
                    string visual = $", centre {centre.x:0},{centre.z:0}";
                    try
                    {
                        var bv = c.baseVisual;
                        if (bv != null) { Vector3 v = bv.transform.position; visual += $", visual at {v.x:0},{v.z:0} {(bv.gameObject.activeInHierarchy ? "shown" : "hidden")}"; }
                    }
                    catch { }
                    sb.Append($"\n  #{t.Index} '{c.name}' {c.magicCircleType} at {p.x:0},{p.z:0} r {c.CalculateWorldRadius():0.#}{visual}; active {c.gameObject.activeInHierarchy}, enabled {c.enabled}, applying {c.isApplyingEffect}, despawning {c.isDespawning}, spawn {c.spawnTimestamp:0.0}, effect {c.startEffectTimestamp:0.0}, despawn {c.startDespawnTimestamp:0.0}, charge {c.chargeTime:0.0}");
                }
                foreach (var d in RitualCircles) sb.Append($"\n  drawn: {d.Type} at {d.Pos.X:0},{d.Pos.Y:0} {d.State}");
                Mod.Log.LogInfo(sb.ToString());
            }
            catch (Exception e) { LogOnce.Error("logging the glyphs", e); }
        }

        /// <summary>
        /// Where a glyph really is: the middle of its trigger collider (the area its effect covers), else its
        /// visual, else its own transform.
        /// </summary>
        static Vector3 GlyphCenter(MagicCircle c)
        {
            try
            {
                var col = c.circleCollider;
                if (col != null) return col.bounds.center;
            }
            catch { }
            try
            {
                var bv = c.baseVisual;
                if (bv != null) return bv.transform.position;
            }
            catch { }
            return c.transform.position;
        }

        bool circlesLogged;

        void TrackTornadoes()
        {
            Tornadoes.Clear();
            for (int i = 0; i < tornadoTransforms.Count; i++)
            {
                try
                {
                    var t = tornadoTransforms[i];
                    if (t == null) continue;
                    Vector3 p = t.position;
                    Tornadoes.Add(new NVec2(p.x, p.z));
                }
                catch { } // destroyed between scans
            }
        }

        /// <summary>
        /// Whether the game is drawing this pointer right now: it's highlighted (the flash when an objective appears
        /// or is pinged, which shows even before an objective pointer's delay is up), its animator's "is shown" flag
        /// is on (what the player sees, set by the pointer's off-screen and on-screen rules), or <c>wasShown</c> is
        /// set. Before 1.2.2 only <c>wasShown</c> was read, and it never came on in the test runs. Plain reads, no
        /// patches.
        /// </summary>
        static bool IsShowing(ScreenPointer sp)
        {
            try
            {
                if (sp.isHighlighted || sp.wasShown) return true;
                return AnimatorShows(sp);
            }
            catch (Exception e) { LogOnce.Error("reading whether a screen pointer is shown", e); return false; }
        }

        static bool animatorBroken;

        /// <summary>The pointer animator's "is shown" flag (false if it has no active animator).</summary>
        internal static bool AnimatorShows(ScreenPointer sp)
        {
            if (animatorBroken) return false;
            try
            {
                var ap = sp.animationPlayer;
                var an = ap != null ? ap.animator : null;
                return an != null && an.isActiveAndEnabled && an.GetBool(ScreenPointerAnimationPlayer.IsShownParameter);
            }
            catch (Exception e)
            {
                animatorBroken = true;
                LogOnce.Error("reading a pointer's animator (falling back to its highlight and wasShown)", e);
                return false;
            }
        }

        /// <summary>
        /// True if the pointer's target is an enemy below boss rank (bosses keep their own icon). Its rank comes back
        /// in <paramref name="rank"/>, and while the pointer shows, the enemy is listed in <see cref="PointedEnemies"/>.
        /// </summary>
        bool TryEnemyPointer(Transform target, bool shown, out EnemyRank rank)
        {
            rank = EnemyRank.Small;
            Enemy enemy;
            try
            {
                IntPtr key = target.Pointer;
                if (!enemyOfTarget.TryGetValue(key, out enemy) || (enemy is object && enemy == null))
                {
                    if (enemyOfTarget.Count > 512) enemyOfTarget.Clear();
                    enemy = target.GetComponentInParent<Enemy>();
                    enemyOfTarget[key] = enemy;
                }
                if (enemy == null) return false;
                var info = InfoFor(enemy);
                rank = ranker.Rank(info.BaseHealth, info.Boss, info.MiniBoss);
                if (rank == EnemyRank.Boss) return false;
                if (shown) PointedEnemies.Add(new PointedEnemy { Target = enemy.transform, Rank = rank });
                return true;
            }
            catch (Exception e)
            {
                LogOnce.Error("checking whether a pointer is on an enemy", e);
                return false;
            }
        }

        /// <summary>True if the pointer's target is an objective piece: a mushroom, push object, herd animal or statue.</summary>
        bool IsPieceObject(Transform target)
        {
            IntPtr key = target.Pointer;
            if (pieceObjectTargets.TryGetValue(key, out bool isPiece)) return isPiece;
            try
            {
                isPiece = target.GetComponentInParent<Collectable>() != null || target.GetComponentInParent<HerdingTarget>() != null
                       || target.GetComponentInParent<PushObjectivePushable>() != null || target.GetComponentInParent<PetrifiedEnemy>() != null;
            }
            catch (Exception e)
            {
                LogOnce.Error("checking whether a pointer is on an objective piece", e);
                isPiece = false;
            }
            if (pieceObjectTargets.Count > 1024) pieceObjectTargets.Clear();
            pieceObjectTargets[key] = isPiece;
            return isPiece;
        }

        /// <summary>The game's icon on this pointer (its first image with a sprite), or null.</summary>
        static Sprite FirstIcon(ScreenPointer sp, out Color color)
        {
            color = Color.white;
            var images = sp.iconImages;
            if (images != null)
                for (int i = 0; i < images.Count; i++)
                {
                    var img = images[i];
                    if (img != null && img.sprite != null)
                    {
                        color = img.color;
                        return img.sprite;
                    }
                }
            return null;
        }

        internal static ulong KeyOf(Transform t)
        {
            try
            {
                var net = t.GetComponentInParent<NetworkObject>();
                if (net != null) return net.NetworkObjectId;
            }
            catch (Exception e) { LogOnce.Error("identifying an objective", e); }
            return KeyOfPosition(t.position);
        }

        /// <summary>A key for something without a NetworkObject that stays put: its rounded position.</summary>
        internal static ulong KeyOfPosition(Vector3 p)
        {
            ulong x = (ulong)((long)Math.Round(p.x) & 0xFFFFFFF), z = (ulong)((long)Math.Round(p.z) & 0xFFFFFFF);
            return 0x8000000000000000UL | (x << 28) | z;
        }

        static bool TryKind(PointerType t, out PoiKind kind)
        {
            switch (t)
            {
                case PointerType.Objective:
                case PointerType.ObjectiveComponent: kind = PoiKind.Objective; return true;
                case PointerType.Boss: kind = PoiKind.Boss; return true;
                case PointerType.ReviveZone: kind = PoiKind.Downed; return true;
                case PointerType.Danger: kind = PoiKind.Danger; return true;
                case PointerType.HealthPickup: kind = PoiKind.Health; return true;
                case PointerType.ArtifactPickup:
                case PointerType.MagnetPickup: kind = PoiKind.Pickup; return true;
                default: kind = PoiKind.Objective; return false; // Player pointers: players are drawn separately.
            }
        }
    }
}
