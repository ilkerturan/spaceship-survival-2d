using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceshipSurvival2D.Core;
using SpaceshipSurvival2D.Data;
using SpaceshipSurvival2D.UI;

namespace SpaceshipSurvival2D.World;

public partial class ShipWorld : Node2D
{
    private sealed class StarPoint
    {
        public Vector2 Pos;
        public float Size;
        public float Alpha;
        public float Speed;
        public Color Tint;
    }

    private sealed class Spark
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Life;
        public float MaxLife;
        public Color Color;
        public float Size;
    }

    private sealed class FloatingNotice
    {
        public Vector2 Pos;
        public string Text = string.Empty;
        public Color Color;
        public float Life;
        public float MaxLife;
    }

    private sealed class PingRing
    {
        public Vector2 WorldPos;
        public Color Color;
        public float Life;
        public float MaxLife;
    }

    [Export] public NodePath SimulationPath { get; set; } = new("../SimulationManager");
    [Export] public NodePath CameraPath { get; set; } = new("../CameraController");

    private SimulationManager _sim = null!;
    private CameraController _camera = null!;
    private Node2D _pawnsRoot = null!;
    private PackedScene _pawnScene = null!;

    private readonly List<ColonistPawn> _pawnNodes = new();
    private readonly Dictionary<string, ShipRoom> _roomLookup = new();
    private readonly List<StarPoint> _stars = new();
    private readonly List<Spark> _sparks = new();
    private readonly List<FloatingNotice> _notices = new();
    private readonly List<PingRing> _pings = new();
    private readonly Random _rng = new();

    private float _elapsed;
    private float _damageSparkTimer;
    private bool _leftPressActive;
    private bool _leftPressMoved;
    private Vector2 _leftPressStart;
    private bool _rightPressActive;
    private bool _rightPressMoved;
    private Vector2 _rightPressStart;
    private Texture2D? _crewSheet;

    public string? HoveredRoomId { get; private set; }
    public string? HoveredPawnId { get; private set; }
    public float CurrentCameraZoom => _camera != null ? _camera.Zoom.X : 1f;

    public event Action<string>? BuildModalRequested;

    public override void _Ready()
    {
        _sim = GetNode<SimulationManager>(SimulationPath);
        _camera = GetNode<CameraController>(CameraPath);
        _pawnScene = GD.Load<PackedScene>("res://scenes/ColonistPawn.tscn");
        _crewSheet = AssetPolicy.UseExternalImages
            ? UiTheme.LoadEventTexture("res://assets/sprites/crew_spritesheet_4x6.png")
            : null;

        _pawnsRoot = new Node2D { Name = "PawnsRoot", YSortEnabled = true, ZIndex = 5 };
        AddChild(_pawnsRoot);

        InitStars(260);
        RebuildRoomCache();
        RebuildPawnNodes();

        _sim.PawnsRebuilt += RebuildPawnNodes;
        _sim.StateChanged += OnSimulationStateChanged;
        _sim.GridRebuilt += OnSimulationStateChanged;
        _sim.SelectionChanged += QueueRedraw;
        _sim.VisualCueEmitted += OnVisualCue;
    }

    public override void _ExitTree()
    {
        if (_sim != null)
        {
            _sim.PawnsRebuilt -= RebuildPawnNodes;
            _sim.StateChanged -= OnSimulationStateChanged;
            _sim.GridRebuilt -= OnSimulationStateChanged;
            _sim.SelectionChanged -= QueueRedraw;
            _sim.VisualCueEmitted -= OnVisualCue;
        }
    }

    private void RebuildRoomCache()
    {
        _roomLookup.Clear();
        for (int i = 0; i < _sim.Rooms.Count; i++)
        {
            var r = _sim.Rooms[i];
            _roomLookup[r.Id] = r;
        }
    }

    private void OnSimulationStateChanged()
    {
        RebuildRoomCache();
        for (int i = 0; i < _pawnNodes.Count; i++)
        {
            _pawnNodes[i].MarkTargetDirty();
        }
        QueueRedraw();
    }

    private void InitStars(int count)
    {
        Color[] tints =
        {
            Colors.White,
            Color.FromHtml("#bae6fd"),
            Color.FromHtml("#e0e7ff"),
            Color.FromHtml("#fef08a"),
            Color.FromHtml("#f5d0fe")
        };
        float maxW = ShipBlueprint.MapWidth * ShipBlueprint.TileSize + 1000f;
        float maxH = ShipBlueprint.MapHeight * ShipBlueprint.TileSize + 800f;
        for (int i = 0; i < count; i++)
        {
            _stars.Add(new StarPoint
            {
                Pos = new Vector2((float)_rng.NextDouble() * maxW - 500f, (float)_rng.NextDouble() * maxH - 400f),
                Size = 0.9f + (float)_rng.NextDouble() * 2.2f,
                Alpha = 0.25f + (float)_rng.NextDouble() * 0.75f,
                Speed = 10f + (float)_rng.NextDouble() * 32f,
                Tint = tints[i % tints.Length]
            });
        }
    }

    private void RebuildPawnNodes()
    {
        foreach (var child in _pawnNodes) child.QueueFree();
        _pawnNodes.Clear();

        for (int i = 0; i < _sim.Pawns.Count; i++)
        {
            var node = _pawnScene.Instantiate<ColonistPawn>();
            node.Initialize(_sim.Pawns[i], i, _sim, this);
            _pawnsRoot.AddChild(node);
            _pawnNodes.Add(node);
        }
    }

    private void OnVisualCue(VisualCue cue)
    {
        var room = _sim.Rooms.FirstOrDefault(r => r.Id == cue.RoomId);
        if (room == null) return;
        Vector2 centerTile = new(
            room.Bounds.Position.X + room.Bounds.Size.X * 0.5f,
            room.Bounds.Position.Y + room.Bounds.Size.Y * 0.5f
        );
        SpawnSparks(centerTile, cue.SparkColor, 14);
        SpawnNotice(new Vector2(centerTile.X, room.Bounds.Position.Y + 0.8f), cue.Text, cue.TextColor);
        _pings.Add(new PingRing
        {
            WorldPos = centerTile * ShipBlueprint.TileSize,
            Color = cue.SparkColor,
            Life = 0f,
            MaxLife = 1.15f
        });
    }

    public void SpawnSparks(Vector2 tilePos, Color color, int count = 8)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float spd = 0.8f + (float)_rng.NextDouble() * 2.2f;
            _sparks.Add(new Spark
            {
                Pos = tilePos,
                Vel = new Vector2(Mathf.Cos(angle) * spd, Mathf.Sin(angle) * spd),
                Life = 0f,
                MaxLife = 0.35f + (float)_rng.NextDouble() * 0.45f,
                Color = color,
                Size = 1.8f + (float)_rng.NextDouble() * 2.2f
            });
        }
    }

    public void SpawnNotice(Vector2 tilePos, string text, Color color)
    {
        _notices.Add(new FloatingNotice
        {
            Pos = tilePos,
            Text = text,
            Color = color,
            Life = 0f,
            MaxLife = 2.2f
        });
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min(0.05f, (float)delta);
        _elapsed += dt;

        float effSpeed = (_sim.GameStarted && !_sim.BriefingPending && !_sim.GameOver && !_sim.GameWon) ? _sim.CurrentSpeedMultiplier : 0f;
        float starSpeed = effSpeed == 0f ? 0.15f : 0.6f + effSpeed * 0.5f;
        float maxStarX = ShipBlueprint.MapWidth * ShipBlueprint.TileSize + 500f;

        foreach (var s in _stars)
        {
            s.Pos.X -= s.Speed * dt * starSpeed;
            if (s.Pos.X < -500f) s.Pos.X = maxStarX;
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var sp = _sparks[i];
            sp.Life += dt;
            if (sp.Life >= sp.MaxLife) { _sparks.RemoveAt(i); continue; }
            sp.Pos += sp.Vel * dt;
            sp.Vel *= 0.93f;
        }

        for (int i = _notices.Count - 1; i >= 0; i--)
        {
            var n = _notices[i];
            n.Life += dt;
            n.Pos.Y -= 0.45f * dt;
            if (n.Life >= n.MaxLife) _notices.RemoveAt(i);
        }

        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            _pings[i].Life += dt;
            if (_pings[i].Life >= _pings[i].MaxLife) _pings.RemoveAt(i);
        }

        if (effSpeed > 0f)
        {
            _damageSparkTimer -= dt * effSpeed;
            if (_damageSparkTimer <= 0f)
            {
                _damageSparkTimer = 0.35f;
                foreach (var r in _sim.Rooms)
                {
                    if ((r.Status == ModuleStatus.Damaged || (r.Status == ModuleStatus.Active && r.Durability < 55f)) && _rng.NextDouble() < 0.35)
                    {
                        Vector2 p = new(
                            r.Bounds.Position.X + 0.5f + (float)_rng.NextDouble() * (r.Bounds.Size.X - 1),
                            r.Bounds.Position.Y + 0.5f + (float)_rng.NextDouble() * (r.Bounds.Size.Y - 1)
                        );
                        SpawnSparks(p, r.Durability < 25f ? Color.FromHtml("#f87171") : Color.FromHtml("#fbbf24"), 3);
                    }
                }
            }
        }

        var nearDoors = new HashSet<Vector2I>();
        foreach (var pawn in _pawnNodes)
        {
            pawn.StepSimulation(dt, effSpeed);
            if (pawn.Data.Role == CrewRole.Expedition) continue;

            int px = Mathf.FloorToInt(pawn.Data.TilePosition.X);
            int py = Mathf.FloorToInt(pawn.Data.TilePosition.Y);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = px + dx, ny = py + dy;
                    if (nx >= 0 && nx < ShipBlueprint.MapWidth && ny >= 0 && ny < ShipBlueprint.MapHeight &&
                        _sim.Grid[nx, ny].Kind == TileKind.Door)
                    {
                        nearDoors.Add(new Vector2I(nx, ny));
                    }
                }
            }
        }

        if (effSpeed > 0f)
        {
            float doorStep = Mathf.Min(1f, dt * effSpeed * 8f);
            for (int x = 0; x < ShipBlueprint.MapWidth; x++)
            {
                for (int y = 0; y < ShipBlueprint.MapHeight; y++)
                {
                    var tile = _sim.Grid[x, y];
                    if (tile.Kind == TileKind.Door)
                    {
                        float target = nearDoors.Contains(new Vector2I(x, y)) ? 1f : 0f;
                        tile.DoorOpen = Mathf.Lerp(tile.DoorOpen, target, doorStep);
                    }
                }
            }
        }

        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_sim.GameStarted || _sim.BriefingPending) return;

        if (@event is InputEventMouseMotion motion)
        {
            if (_leftPressActive && motion.Position.DistanceTo(_leftPressStart) > 6f) _leftPressMoved = true;
            if (_rightPressActive && motion.Position.DistanceTo(_rightPressStart) > 6f) _rightPressMoved = true;
            UpdateHover(GetGlobalMousePosition());
        }
        else if (@event is InputEventMouseButton btn && btn.ButtonIndex == MouseButton.Left)
        {
            if (btn.Pressed)
            {
                _leftPressActive = true;
                _leftPressMoved = false;
                _leftPressStart = btn.Position;
            }
            else
            {
                bool wasClick = _leftPressActive && !_leftPressMoved;
                _leftPressActive = false;
                if (wasClick) HandleWorldClick(GetGlobalMousePosition());
            }
        }
        else if (@event is InputEventMouseButton rbtn && rbtn.ButtonIndex == MouseButton.Right)
        {
            if (rbtn.Pressed)
            {
                _rightPressActive = true;
                _rightPressMoved = false;
                _rightPressStart = rbtn.Position;
            }
            else
            {
                bool wasRightClick = _rightPressActive && !_rightPressMoved;
                _rightPressActive = false;
                if (wasRightClick) HandleRightClickOrder(GetGlobalMousePosition());
            }
        }
    }

    private void UpdateHover(Vector2 worldPos)
    {
        HoveredPawnId = HitTestPawn(worldPos);
        HoveredRoomId = HoveredPawnId != null ? null : HitTestRoom(worldPos);
    }

    private void HandleWorldClick(Vector2 worldPos)
    {
        string? pawnId = HitTestPawn(worldPos);
        if (pawnId != null)
        {
            _sim.SelectPawn(pawnId, follow: false);
            return;
        }

        string? roomId = HitTestRoom(worldPos);
        if (roomId != null)
        {
            bool wasSelected = _sim.SelectedKind == SelectionKind.Room && _sim.SelectedId == roomId;
            _sim.SelectRoom(roomId);
            var room = _sim.Rooms.FirstOrDefault(r => r.Id == roomId);
            if (wasSelected && room?.Type == ModuleType.Empty)
            {
                BuildModalRequested?.Invoke(roomId);
            }
            return;
        }

        _sim.SelectRoom(null);
    }

    private void HandleRightClickOrder(Vector2 worldPos)
    {
        if (_sim.SelectedKind != SelectionKind.Pawn || string.IsNullOrEmpty(_sim.SelectedId)) return;
        int tx = Mathf.FloorToInt(worldPos.X / ShipBlueprint.TileSize);
        int ty = Mathf.FloorToInt(worldPos.Y / ShipBlueprint.TileSize);
        if (!ShipBlueprint.IsWalkable(_sim.Grid, tx, ty)) return;

        var pawnNode = _pawnNodes.FirstOrDefault(p => p.Data.Id == _sim.SelectedId);
        if (pawnNode != null && pawnNode.OrderMoveTo(new Vector2I(tx, ty)))
        {
            SpawnSparks(new Vector2(tx + 0.5f, ty + 0.5f), Color.FromHtml("#38bdf8"), 6);
            SpawnNotice(new Vector2(tx + 0.5f, ty + 0.2f), LocalizationService.Bi("Yönlendirildi", "Move Order"), Color.FromHtml("#38bdf8"));
        }
    }

    private string? HitTestPawn(Vector2 worldPos)
    {
        Vector2 tilePos = worldPos / ShipBlueprint.TileSize;
        string? closest = null;
        float bestDist = 0.6f;
        foreach (var p in _sim.Pawns)
        {
            if (p.Role == CrewRole.Expedition) continue;
            float d = p.TilePosition.DistanceTo(tilePos);
            if (d < bestDist)
            {
                bestDist = d;
                closest = p.Id;
            }
        }
        return closest;
    }

    private string? HitTestRoom(Vector2 worldPos)
    {
        int tx = Mathf.FloorToInt(worldPos.X / ShipBlueprint.TileSize);
        int ty = Mathf.FloorToInt(worldPos.Y / ShipBlueprint.TileSize);
        foreach (var r in _sim.Rooms)
        {
            if (r.Bounds.HasPoint(new Vector2I(tx, ty))) return r.Id;
        }
        return null;
    }

    public override void _Draw()
    {
        const int ts = ShipBlueprint.TileSize;
        float t = _elapsed;
        string lang = LocalizationService.CurrentLanguage;

        // 1. Parallax starfield
        foreach (var s in _stars)
        {
            float twinkle = 0.7f + 0.3f * Mathf.Sin(t * 2.2f + s.Pos.X * 0.04f);
            Color c = s.Tint;
            c.A = s.Alpha * twinkle;
            DrawRect(new Rect2(s.Pos, new Vector2(s.Size, s.Size)), c);
        }

        // 2. Twin stern engine exhaust plumes
        bool warpActive = _sim.Mode == GameMode.NewEarth &&
                          _sim.HasInstalledModule(ModuleType.WarpDrive) &&
                          _sim.Resources[ResourceType.Energy].Amount >= 1500f;
        float plumeLen = (warpActive ? 148f : 68f) + Mathf.Sin(t * 18f) * 10f;
        Color plumeCore = warpActive ? new Color(0.75f, 0.52f, 0.99f, 0.85f) : new Color(0.22f, 0.74f, 0.97f, 0.82f);
        Color plumeTip = new(plumeCore.R, plumeCore.G, plumeCore.B, 0f);

        foreach (float ey in new[] { 11f * ts, 23f * ts })
        {
            float ex = 2f * ts;
            Vector2[] pts = { new(ex, ey - ts * 1.4f), new(ex - plumeLen, ey), new(ex, ey + ts * 1.4f) };
            Color[] cols = { plumeCore, plumeTip, plumeCore };
            DrawPolygon(pts, cols);
        }

        // Optional Shield hull field (base shield = subtle cyan-indigo, Quantum Shield = vivid indigo)
        if (_sim.HasActiveModule(ModuleType.Shield))
        {
            bool quantum = _sim.IsTechUnlocked("t_shields_2");
            Vector2 center = new(ShipBlueprint.MapWidth * ts * 0.5f, ShipBlueprint.MapHeight * ts * 0.5f);
            Color fieldCol = quantum
                ? new Color(0.51f, 0.55f, 0.97f, 0.24f + 0.10f * Mathf.Sin(t * 2.6f))
                : new Color(0.22f, 0.74f, 0.97f, 0.12f + 0.05f * Mathf.Sin(t * 2.0f));
            DrawSetTransform(center, 0f, new Vector2(1.0f, 0.72f));
            DrawArc(Vector2.Zero, ShipBlueprint.MapWidth * ts * 0.49f, 0f, Mathf.Tau, 72, fieldCol, quantum ? 5f : 2.5f, true);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // Emergency crisis hull glow (low O2, severe casualties, or mutiny risk)
        bool crisis = _sim.Resources[ResourceType.Oxygen].Amount < 25f || _sim.Morale <= 30f || _sim.Injured.Severe > 0;
        if (crisis)
        {
            float ep = 0.08f + 0.09f * Mathf.Abs(Mathf.Sin(t * 3.4f));
            Rect2 hullAura = new(3 * ts, 7 * ts, 40 * ts, 20 * ts);
            DrawRect(hullAura, new Color(0.95f, 0.18f, 0.22f, ep), false, 8f);
        }

        var roomMap = _roomLookup;

        // 3. Tilemap Pass
        for (int y = 0; y < ShipBlueprint.MapHeight; y++)
        {
            for (int x = 0; x < ShipBlueprint.MapWidth; x++)
            {
                var tile = _sim.Grid[x, y];
                if (tile.Kind == TileKind.Void) continue;

                Rect2 rect = new(x * ts, y * ts, ts, ts);

                switch (tile.Kind)
                {
                    case TileKind.HullWall:
                        DrawRect(rect, Color.FromHtml("#253247"));
                        DrawRect(new Rect2(rect.Position.X + 2, rect.Position.Y + 2, ts - 4, 4), Color.FromHtml("#334561"));
                        DrawRect(rect, Color.FromHtml("#0f172a"), false, 1f);
                        break;

                    case TileKind.InnerWall:
                        DrawRect(rect, Color.FromHtml("#1b2638"));
                        DrawRect(new Rect2(rect.Position.X + 3, rect.Position.Y + 3, ts - 6, ts - 6), Color.FromHtml("#2b3b54"));
                        DrawRect(rect, Color.FromHtml("#0b1220"), false, 1f);
                        break;

                    case TileKind.Engine:
                        DrawRect(rect, Color.FromHtml("#1e293b"));
                        DrawRect(new Rect2(rect.Position.X + 2, rect.Position.Y + 6, 8, ts - 12),
                            warpActive ? Color.FromHtml("#a855f7") : Color.FromHtml("#38bdf8"));
                        break;

                    case TileKind.Window:
                        DrawRect(rect, Color.FromHtml("#16283d"));
                        DrawRect(new Rect2(rect.Position.X + 4, rect.Position.Y + 4, ts - 8, ts - 8), new Color(0.22f, 0.74f, 0.97f, 0.45f));
                        DrawRect(new Rect2(rect.Position.X + 4, rect.Position.Y + 4, ts - 8, ts - 8), Color.FromHtml("#7dd3fc"), false, 1f);
                        break;

                    case TileKind.Corridor:
                        DrawRect(rect, Color.FromHtml("#121b2b"));
                        DrawRect(rect, new Color(0.58f, 0.64f, 0.72f, 0.08f), false, 1f);
                        if (y == ShipBlueprint.CorridorYTop)
                            DrawRect(new Rect2(rect.Position.X + 6, rect.Position.Y + ts - 2, ts - 12, 2), new Color(0.22f, 0.74f, 0.97f, 0.18f));
                        break;

                    case TileKind.RoomFloor:
                    case TileKind.LockedFloor:
                        ShipRoom? rm = tile.RoomId != null && roomMap.TryGetValue(tile.RoomId, out var found) ? found : null;
                        Color floorCol = rm != null
                            ? (rm.Status == ModuleStatus.Damaged
                                ? Color.FromHtml("#241418")
                                : (!rm.PowerEnabled || !rm.IsPowered) && rm.Status == ModuleStatus.Active
                                    ? ModuleCatalog.Modules[rm.Type].FloorColor.Darkened(0.38f)
                                    : ModuleCatalog.Modules[rm.Type].FloorColor)
                            : Color.FromHtml("#162033");
                        DrawRect(rect, floorCol);
                        DrawRect(rect, new Color(1, 1, 1, 0.045f), false, 1f);
                        break;

                    case TileKind.Door:
                        DrawRect(rect, Color.FromHtml("#121b2b"));
                        float open = tile.DoorOpen;
                        bool verticalDoor = x == 8 || x == 38;
                        Color leafCol = Color.FromHtml("#475569");
                        if (verticalDoor)
                        {
                            float leafH = (ts * 0.5f) * (1f - open * 0.82f);
                            DrawRect(new Rect2(rect.Position.X + 10, rect.Position.Y, 12, leafH), leafCol);
                            DrawRect(new Rect2(rect.Position.X + 10, rect.End.Y - leafH, 12, leafH), leafCol);
                        }
                        else
                        {
                            float leafW = (ts * 0.5f) * (1f - open * 0.82f);
                            DrawRect(new Rect2(rect.Position.X, rect.Position.Y + 10, leafW, 12), leafCol);
                            DrawRect(new Rect2(rect.End.X - leafW, rect.Position.Y + 10, leafW, 12), leafCol);
                        }
                        DrawRect(new Rect2(rect.Position.X + ts * 0.5f - 2, rect.Position.Y + ts * 0.5f - 2, 4, 4),
                            open > 0.35f ? Color.FromHtml("#4ade80") : Color.FromHtml("#38bdf8"));
                        break;
                }
            }
        }

        // 4. Room Equipment, Overlays, Worker Badges, Power Warnings, Progress Bars, Labels
        Font font = ThemeDB.FallbackFont;
        foreach (var room in _sim.Rooms)
        {
            DrawRoomEquipment(room, t);

            Rect2 rRect = new(
                room.Bounds.Position.X * ts,
                room.Bounds.Position.Y * ts,
                room.Bounds.Size.X * ts,
                room.Bounds.Size.Y * ts
            );
            var def = ModuleCatalog.Modules[room.Type];

            // Overlay Heatmap Modes + Explicit Numeric Labels
            string? overlayStatText = null;
            if (_sim.Overlay == OverlayMode.Oxygen && room.Status != ModuleStatus.Locked)
            {
                float o2 = _sim.Resources[ResourceType.Oxygen].Amount / Mathf.Max(1f, _sim.Resources[ResourceType.Oxygen].MaxCapacity);
                Color tint = o2 > 0.5f ? new Color(0.22f, 0.74f, 0.97f, 0.16f + o2 * 0.18f) : new Color(0.97f, 0.44f, 0.44f, 0.24f + (1f - o2) * 0.25f);
                DrawRect(rRect, tint);
                overlayStatText = $"O₂ {Mathf.RoundToInt(o2 * 100f)}%";
            }
            else if (_sim.Overlay == OverlayMode.Durability && room.Status != ModuleStatus.Locked && room.Type != ModuleType.Empty)
            {
                float d = room.Durability / 100f;
                Color tint = d > 0.65f ? new Color(0.29f, 0.87f, 0.5f, 0.22f)
                    : d > 0.3f ? new Color(0.98f, 0.8f, 0.08f, 0.28f)
                    : new Color(0.97f, 0.44f, 0.44f, 0.38f);
                DrawRect(rRect, tint);
                overlayStatText = $"HP {Mathf.FloorToInt(room.Durability)}%";
            }
            else if (_sim.Overlay == OverlayMode.Power && room.Status == ModuleStatus.Active)
            {
                Color tint = !room.PowerEnabled || !room.IsPowered
                    ? new Color(0.97f, 0.44f, 0.44f, 0.30f)
                    : room.Type is ModuleType.Generator or ModuleType.Battery
                        ? new Color(0.98f, 0.8f, 0.08f, 0.28f)
                        : new Color(0.22f, 0.74f, 0.97f, 0.14f);
                DrawRect(rRect, tint);
                overlayStatText = !room.PowerEnabled ? "OFF"
                    : !room.IsPowered ? "NO PWR"
                    : room.Type == ModuleType.Generator ? $"+{100 * room.Level}E"
                    : def.HourlyPowerDraw > 0 ? $"-{def.HourlyPowerDraw:0}E"
                    : "OK";
            }

            if (overlayStatText != null)
            {
                Rect2 statBg = new(rRect.GetCenter().X - 30f, rRect.GetCenter().Y - 9f, 60f, 18f);
                DrawRect(statBg, new Color(0.02f, 0.04f, 0.09f, 0.88f));
                DrawString(font, new Vector2(statBg.Position.X, statBg.Position.Y + 13f), overlayStatText,
                    HorizontalAlignment.Center, statBg.Size.X, 11, Colors.White);
            }

            // Hover / selection border
            bool isSelected = _sim.SelectedKind == SelectionKind.Room && _sim.SelectedId == room.Id;
            bool isHovered = HoveredRoomId == room.Id;
            if (isSelected || isHovered)
            {
                DrawRect(rRect.Grow(-1.5f),
                    isSelected ? Color.FromHtml("#38bdf8") : new Color(0.89f, 0.91f, 0.94f, 0.55f),
                    false, isSelected ? 3f : 1.5f);
            }

            // Unpowered room warning banner
            if (room.Status == ModuleStatus.Active && !room.IsCore && (!room.PowerEnabled || !room.IsPowered))
            {
                string pTxt = !room.PowerEnabled ? LocalizationService.Bi("KAPALI", "OFF") : LocalizationService.Bi("GÜÇ YOK", "NO PWR");
                Rect2 pRect = new(rRect.Position.X + 18f, rRect.GetCenter().Y + 12f, rRect.Size.X - 36f, 16f);
                DrawRect(pRect, new Color(0.35f, 0.08f, 0.1f, 0.90f));
                DrawRect(pRect, Color.FromHtml("#f87171"), false, 1f);
                DrawString(font, new Vector2(pRect.Position.X, pRect.Position.Y + 12f), pTxt,
                    HorizontalAlignment.Center, pRect.Size.X, 10, Color.FromHtml("#fecaca"));
            }

            // Construction / Upgrading / Dismantling bar
            if (room.Status is ModuleStatus.UnderConstruction or ModuleStatus.Upgrading or ModuleStatus.Dismantling)
            {
                Rect2 barBg = new(rRect.Position.X + 12, rRect.GetCenter().Y - 6, rRect.Size.X - 24, 13);
                DrawRect(barBg, new Color(0.01f, 0.02f, 0.09f, 0.88f));
                Color fillCol = room.Status switch
                {
                    ModuleStatus.Upgrading => Color.FromHtml("#38bdf8"),
                    ModuleStatus.Dismantling => Color.FromHtml("#f87171"),
                    _ => Color.FromHtml("#facc15")
                };
                DrawRect(new Rect2(barBg.Position.X + 1, barBg.Position.Y + 1, (barBg.Size.X - 2) * (room.BuildProgress / 100f), barBg.Size.Y - 2), fillCol);
                DrawString(font, new Vector2(barBg.Position.X, barBg.Position.Y + 10.5f), $"{Mathf.FloorToInt(room.BuildProgress)}%",
                    HorizontalAlignment.Center, barBg.Size.X, 10, Colors.White);
            }

            // Durability bar when < 100%
            if ((room.Status is ModuleStatus.Active or ModuleStatus.Damaged) && room.Durability < 99.5f)
            {
                Rect2 dBg = new(rRect.Position.X + 14, rRect.End.Y - 12, rRect.Size.X - 28, 5);
                DrawRect(dBg, new Color(0.01f, 0.02f, 0.09f, 0.82f));
                Color dCol = room.Durability > 50f ? Color.FromHtml("#4ade80") : room.Durability > 20f ? Color.FromHtml("#facc15") : Color.FromHtml("#f87171");
                DrawRect(new Rect2(dBg.Position, new Vector2(dBg.Size.X * (room.Durability / 100f), dBg.Size.Y)), dCol);
            }

            // Worker occupancy badge (e.g. "2/5") on staffed rooms
            if (room.Status == ModuleStatus.Active && def.AssociatedRole.HasValue && room.PowerEnabled)
            {
                var role = def.AssociatedRole.Value;
                int curW = _sim.GetRoleCount(role);
                int capW = _sim.GetRoleCapacity(role);
                string occ = $"{curW}/{capW}";
                Rect2 oRect = new(rRect.End.X - 34f, rRect.End.Y - 28f, 30f, 14f);
                DrawRect(oRect, new Color(0.02f, 0.04f, 0.08f, 0.85f));
                DrawString(font, new Vector2(oRect.Position.X, oRect.Position.Y + 11f), occ,
                    HorizontalAlignment.Center, oRect.Size.X, 10,
                    curW > 0 ? ModuleCatalog.Roles[role].UniformColor : Color.FromHtml("#94a3b8"));
            }

            // Room title badge (localized)
            string shortLbl = def.GetShortLabel(lang);
            string label = room.Level > 1 && !room.IsCore
                ? $"{shortLbl} Lv.{room.Level}"
                : room.Type == ModuleType.Empty ? $"{room.SlotCode} {shortLbl}" : shortLbl;

            const int lblFontSize = 10;
            Vector2 sz = font.GetStringSize(label, HorizontalAlignment.Center, -1, lblFontSize);
            float badgeW = Mathf.Min(rRect.Size.X - 8f, sz.X + 12f);
            Rect2 badgeRect = new(rRect.Position.X + (rRect.Size.X - badgeW) * 0.5f, rRect.Position.Y + 4f, badgeW, 15f);
            DrawRect(badgeRect, new Color(0.02f, 0.04f, 0.08f, 0.82f));
            DrawString(font, new Vector2(badgeRect.Position.X, badgeRect.Position.Y + 11.5f), label,
                HorizontalAlignment.Center, badgeRect.Size.X, lblFontSize,
                room.Status == ModuleStatus.Damaged ? Color.FromHtml("#f87171") : def.AccentColor);
        }

        // Power conduit overlay lines
        if (_sim.Overlay == OverlayMode.Power)
        {
            Color lineCol = new(0.98f, 0.8f, 0.08f, 0.78f);
            float spineY = (ShipBlueprint.CorridorYTop + 1) * ts;
            DrawDashedLine(new Vector2(ShipBlueprint.CorridorXMin * ts, spineY), new Vector2((ShipBlueprint.CorridorXMax + 1) * ts, spineY), lineCol, 3f, 8f);
            foreach (var r in _sim.Rooms)
            {
                if (r.Status != ModuleStatus.Active) continue;
                Color branchCol = r.IsPowered ? lineCol : new Color(0.97f, 0.44f, 0.44f, 0.75f);
                Vector2 rc = new((r.Bounds.Position.X + r.Bounds.Size.X * 0.5f) * ts, (r.Bounds.Position.Y + r.Bounds.Size.Y * 0.5f) * ts);
                DrawDashedLine(new Vector2(rc.X, spineY), rc, branchCol, 2.5f, 6f);
            }
        }

        // 5. Expanding alert / radar ping rings
        foreach (var ping in _pings)
        {
            float prog = ping.Life / ping.MaxLife;
            float rad = 14f + prog * 76f;
            Color pc = ping.Color;
            pc.A = (1f - prog) * 0.85f;
            DrawArc(ping.WorldPos, rad, 0f, Mathf.Tau, 36, pc, 2.6f * (1f - prog * 0.6f), true);
        }

        // 6. Sparks
        foreach (var sp in _sparks)
        {
            Color c = sp.Color;
            c.A = Mathf.Max(0f, 1f - sp.Life / sp.MaxLife);
            DrawCircle(sp.Pos * ts, sp.Size, c);
        }

        // 7. Floating world notices
        foreach (var n in _notices)
        {
            float alpha = Mathf.Max(0f, 1f - n.Life / n.MaxLife);
            Vector2 wp = n.Pos * ts;
            Vector2 sz = font.GetStringSize(n.Text, HorizontalAlignment.Center, -1, 12);
            float w = sz.X + 12f;
            DrawRect(new Rect2(wp.X - w * 0.5f, wp.Y - 12f, w, 18f), new Color(0.01f, 0.02f, 0.09f, 0.82f * alpha));
            Color tc = n.Color;
            tc.A = alpha;
            DrawString(font, new Vector2(wp.X - w * 0.5f, wp.Y + 1f), n.Text, HorizontalAlignment.Center, w, 12, tc);
        }
    }

    private void DrawRoomEquipment(ShipRoom room, float t)
    {
        const int ts = ShipBlueprint.TileSize;
        float bx = room.Bounds.Position.X * ts;
        float by = room.Bounds.Position.Y * ts;
        float bw = room.Bounds.Size.X * ts;
        float bh = room.Bounds.Size.Y * ts;
        Vector2 c = new(bx + bw * 0.5f, by + bh * 0.5f);

        if (room.Status == ModuleStatus.Locked)
        {
            DrawRect(new Rect2(bx + 10, by + 10, bw - 20, bh - 20), new Color(0.58f, 0.64f, 0.72f, 0.2f), false, 1.5f);
            return;
        }

        if (room.Type == ModuleType.Empty)
        {
            DrawRect(new Rect2(bx + 12, by + 12, bw - 24, bh - 24), new Color(0.22f, 0.74f, 0.97f, 0.22f), false, 1.5f);
            Color plusCol = new(0.22f, 0.74f, 0.97f, 0.35f);
            DrawLine(c + new Vector2(-10, 0), c + new Vector2(10, 0), plusCol, 2f);
            DrawLine(c + new Vector2(0, -10), c + new Vector2(0, 10), plusCol, 2f);
            return;
        }

        if (room.Status == ModuleStatus.UnderConstruction)
        {
            DrawRect(new Rect2(bx + 8, by + 8, bw - 16, bh - 16), new Color(0.98f, 0.8f, 0.08f, 0.14f));
            DrawRect(new Rect2(bx + 8, by + 8, bw - 16, bh - 16), new Color(0.98f, 0.8f, 0.08f, 0.55f), false, 1.5f);
            return;
        }

        bool powered = room.Status == ModuleStatus.Active && room.PowerEnabled && room.IsPowered;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);

        switch (room.Type)
        {
            case ModuleType.CryoBay:
                bool danger = room.Durability < 50f;
                Color glow = danger ? new Color(0.97f, 0.44f, 0.44f, 0.35f + pulse * 0.45f) : new Color(0.13f, 0.83f, 0.93f, 0.26f + pulse * 0.24f);
                for (int row = 0; row < 4; row++)
                {
                    foreach (float colOff in new[] { 10f, bw - 34f })
                    {
                        Rect2 pod = new(bx + colOff, by + 16f + row * 42f, 24f, 30f);
                        DrawRect(pod, Color.FromHtml("#0b1929"));
                        DrawRect(pod, Color.FromHtml("#334155"), false, 1.5f);
                        if (_sim.Colonists > 0)
                        {
                            if (_crewSheet != null)
                            {
                                DrawTextureRectRegion(_crewSheet, pod.Grow(-2f), new Rect2(0, 3 * 256, 256, 256), new Color(0.85f, 0.97f, 1f, 0.85f));
                            }
                            else
                            {
                                // Procedural frozen sleeper silhouette inside pod
                                Vector2 pc = pod.GetCenter();
                                DrawRect(new Rect2(pc.X - 5f, pc.Y - 1f, 10f, 10f), Color.FromHtml("#bae6fd"));
                                DrawCircle(new Vector2(pc.X, pc.Y - 6f), 4.2f, Color.FromHtml("#e0f2fe"));
                            }
                        }
                        DrawRect(pod.Grow(-3f), glow);
                    }
                }
                break;

            case ModuleType.Bridge:
                Rect2 holo = new(c.X - 22f, c.Y - 26f, 44f, 52f);
                DrawRect(holo, Color.FromHtml("#0c1c30"));
                DrawRect(holo, Color.FromHtml("#38bdf8"), false, 1.5f);
                DrawArc(c, 12f + pulse * 2f, 0f, Mathf.Tau, 24, new Color(0.22f, 0.74f, 0.97f, 0.45f + pulse * 0.4f), 1.5f);
                for (int row = 0; row < 3; row++)
                {
                    float py = by + 28f + row * 50f;
                    DrawRect(new Rect2(bx + bw - 22f, py, 14f, 34f), Color.FromHtml("#1e293b"));
                    DrawRect(new Rect2(bx + bw - 20f, py + 4f, 4f, 26f), Color.FromHtml("#38bdf8"));
                }
                break;

            case ModuleType.Generator:
                foreach (float sx in new[] { bx + 10f, bx + bw - 28f })
                {
                    Rect2 coil = new(sx, by + 20f, 18f, bh - 40f);
                    DrawRect(coil, Color.FromHtml("#332919"));
                    DrawRect(coil, Color.FromHtml("#713f12"), false, 1.5f);
                }
                DrawCircle(c, 28f, Color.FromHtml("#1c1917"));
                DrawArc(c, 28f, 0f, Mathf.Tau, 32, powered ? Color.FromHtml("#facc15") : Color.FromHtml("#64748b"), 3f);
                if (powered)
                {
                    DrawCircle(c, 20f, new Color(0.98f, 0.8f, 0.08f, 0.45f + pulse * 0.35f));
                    DrawCircle(c, 10f, Color.FromHtml("#fef08a"));
                }
                break;

            case ModuleType.LifeSupport:
                foreach (float oy in new[] { by + 54f, by + bh - 54f })
                {
                    Vector2 tc = new(c.X, oy);
                    DrawCircle(tc, 22f, Color.FromHtml("#0e2438"));
                    DrawArc(tc, 22f, 0f, Mathf.Tau, 28, powered ? Color.FromHtml("#38bdf8") : Color.FromHtml("#475569"), 2f);
                    float ang = powered ? t * 2.4f : 0f;
                    Color bladeCol = powered ? Color.FromHtml("#7dd3fc") : Color.FromHtml("#64748b");
                    for (int b = 0; b < 4; b++)
                    {
                        float a = ang + b * Mathf.Pi * 0.5f;
                        DrawLine(tc, tc + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 16f, bladeCol, 2f);
                    }
                }
                foreach (float sx in new[] { bx + 8f, bx + bw - 22f })
                    DrawRect(new Rect2(sx, by + 22f, 14f, bh - 44f), Color.FromHtml("#155e75"));
                break;

            case ModuleType.Hydroponics:
                foreach (float sx in new[] { bx + 8f, bx + bw - 44f })
                {
                    for (int bed = 0; bed < 3; bed++)
                    {
                        Rect2 bRect = new(sx, by + 18f + bed * 62f, 36f, 46f);
                        DrawRect(bRect, Color.FromHtml("#1a2e23"));
                        DrawRect(bRect, Color.FromHtml("#166534"), false, 1.5f);
                        Color plantCol = powered ? Color.FromHtml("#4ade80") : Color.FromHtml("#3f6212");
                        for (int r = 0; r < 3; r++)
                            for (int col = 0; col < 2; col++)
                                DrawCircle(new Vector2(sx + 11f + col * 14f, bRect.Position.Y + 10f + r * 13f), 4.2f, plantCol);
                    }
                }
                break;

            case ModuleType.Catcher:
                DrawRect(new Rect2(bx + 12, by + 18, bw - 24, bh - 36), Color.FromHtml("#64748b"), false, 2f);
                DrawRect(new Rect2(c.X - 22, c.Y - 22, 44, 44), Color.FromHtml("#334155"));
                DrawRect(new Rect2(bx + 16, by + 24, 22, 22), Color.FromHtml("#475569"));
                DrawRect(new Rect2(bx + bw - 38, by + 24, 22, 22), Color.FromHtml("#475569"));
                DrawRect(new Rect2(bx + 22, by + 30, 8, 8), Color.FromHtml("#a855f7"));
                break;

            case ModuleType.Battery:
                float eRatio = _sim.Resources[ResourceType.Energy].Amount / Mathf.Max(1f, _sim.Resources[ResourceType.Energy].MaxCapacity);
                foreach (float sx in new[] { bx + 10f, bx + bw - 42f })
                {
                    for (int bank = 0; bank < 3; bank++)
                    {
                        Rect2 cell = new(sx, by + 20f + bank * 60f, 32f, 44f);
                        DrawRect(cell, Color.FromHtml("#1e293b"));
                        DrawRect(cell, Color.FromHtml("#854d0e"), false, 1.5f);
                        float fillH = Mathf.Max(4f, 36f * eRatio);
                        DrawRect(new Rect2(sx + 5f, cell.End.Y - 4f - fillH, 22f, fillH),
                            eRatio > 0.25f ? Color.FromHtml("#eab308") : Color.FromHtml("#f87171"));
                    }
                }
                break;

            case ModuleType.WaterPurifier:
                foreach (float sx in new[] { bx + 10f, bx + bw - 40f })
                {
                    Rect2 tank = new(sx, by + 24f, 30f, bh - 48f);
                    DrawRect(tank, Color.FromHtml("#0f2942"));
                    DrawRect(tank, Color.FromHtml("#3b82f6"), false, 1.5f);
                }
                DrawCircle(c, 20f, new Color(0.38f, 0.65f, 0.98f, powered ? (0.35f + pulse * 0.25f) : 0.12f));
                break;

            case ModuleType.WaterTank:
                float wRatio = _sim.Resources[ResourceType.Water].Amount / Mathf.Max(1f, _sim.Resources[ResourceType.Water].MaxCapacity);
                foreach (float ty in new[] { by + 58f, by + bh - 58f })
                {
                    Vector2 tc = new(c.X, ty);
                    DrawCircle(tc, 30f, Color.FromHtml("#0c1f36"));
                    DrawArc(tc, 30f, 0f, Mathf.Tau, 28, Color.FromHtml("#3b82f6"), 2f);
                    DrawCircle(tc, Mathf.Max(6f, 26f * Mathf.Sqrt(wRatio)), new Color(0.23f, 0.51f, 0.96f, 0.48f));
                }
                break;

            case ModuleType.FoodStorage:
            case ModuleType.CargoHold:
                Color crateCol = room.Type == ModuleType.FoodStorage ? Color.FromHtml("#fb923c") : Color.FromHtml("#94a3b8");
                Color crateFill = new(crateCol.R, crateCol.G, crateCol.B, 0.28f);
                foreach (float sx in new[] { bx + 10f, bx + bw - 42f })
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Rect2 cr = new(sx, by + 18f + i * 45f, 32f, 34f);
                        DrawRect(cr, Color.FromHtml("#1e293b"));
                        DrawRect(cr.Grow(-4f), crateFill);
                        DrawRect(cr, crateCol, false, 1.2f);
                    }
                }
                break;

            case ModuleType.Laboratory:
                foreach (float sx in new[] { bx + 10f, bx + bw - 38f })
                {
                    Rect2 desk = new(sx, by + 22f, 28f, bh - 44f);
                    DrawRect(desk, Color.FromHtml("#1e1633"));
                    DrawRect(desk, Color.FromHtml("#a855f7"), false, 1.5f);
                }
                DrawArc(c, 18f, 0f, Mathf.Tau, 28, new Color(0.75f, 0.52f, 0.99f, powered ? (0.45f + pulse * 0.45f) : 0.18f), 2f);
                break;

            case ModuleType.Medbay:
                DrawRect(new Rect2(c.X - 5, c.Y - 16, 10, 32), new Color(0.97f, 0.44f, 0.44f, 0.24f));
                DrawRect(new Rect2(c.X - 16, c.Y - 5, 32, 10), new Color(0.97f, 0.44f, 0.44f, 0.24f));
                int shown = 0;
                foreach (float sx in new[] { bx + 10f, bx + bw - 42f })
                {
                    for (int b = 0; b < 3; b++)
                    {
                        Rect2 bed = new(sx, by + 20f + b * 60f, 32f, 42f);
                        DrawRect(bed, Color.FromHtml("#f8fafc"));
                        DrawRect(bed, Color.FromHtml("#f87171"), false, 1.5f);
                        DrawRect(new Rect2(sx + 5, bed.Position.Y + 4, 22, 8), Color.FromHtml("#cbd5e1"));
                        if (shown < _sim.Injured.Total)
                        {
                            DrawCircle(new Vector2(sx + 16, bed.Position.Y + 24), 6f, Color.FromHtml("#ef4444"));
                            shown++;
                        }
                    }
                }
                break;

            case ModuleType.Radar:
                foreach (float r in new[] { 16f, 32f, 46f })
                    DrawArc(c, r, 0f, Mathf.Tau, 32, new Color(0.2f, 0.83f, 0.6f, 0.35f), 1.5f);
                if (powered)
                {
                    float sweep = t * 1.9f;
                    DrawLine(c, c + new Vector2(Mathf.Cos(sweep), Mathf.Sin(sweep)) * 46f, Color.FromHtml("#34d399"), 2.5f);
                }
                break;

            case ModuleType.Shield:
                DrawArc(c, 26f + (powered ? pulse * 4f : 0f), 0f, Mathf.Tau, 32, powered ? Color.FromHtml("#818cf8") : Color.FromHtml("#475569"), 3f);
                DrawCircle(c, 18f, new Color(0.51f, 0.55f, 0.97f, powered ? (0.25f + pulse * 0.25f) : 0.08f));
                break;

            case ModuleType.Refinery:
                Rect2 furn = new(c.X - 28f, c.Y - 36f, 56f, 72f);
                DrawRect(furn, Color.FromHtml("#29170f"));
                DrawRect(furn, Color.FromHtml("#f97316"), false, 2f);
                if (powered) DrawCircle(c, 14f, new Color(0.98f, 0.57f, 0.24f, 0.5f + pulse * 0.4f));
                break;

            case ModuleType.RecreationRoom:
                DrawCircle(c, 22f, Color.FromHtml("#3b1c3f"));
                DrawArc(c, 22f, 0f, Mathf.Tau, 28, Color.FromHtml("#f472b6"), 1.5f);
                foreach (float sx in new[] { bx + 12f, bx + bw - 30f })
                    DrawRect(new Rect2(sx, by + 32f, 18f, bh - 64f), Color.FromHtml("#701a75"));
                break;

            case ModuleType.Armory:
                foreach (float sx in new[] { bx + 10f, bx + bw - 34f })
                {
                    Rect2 rack = new(sx, by + 20f, 24f, bh - 40f);
                    DrawRect(rack, Color.FromHtml("#2a1215"));
                    DrawRect(rack, Color.FromHtml("#ef4444"), false, 1.5f);
                }
                DrawRect(new Rect2(c.X - 14f, c.Y - 22f, 28f, 44f), Color.FromHtml("#ef4444"), false, 1.5f);
                break;

            case ModuleType.CommsArray:
                for (int i = 0; i < 3; i++)
                {
                    float rad = 12f + i * 14f + (powered ? pulse * 4f : 0f);
                    DrawArc(c, rad, -0.9f, 0.9f, 16, Color.FromHtml("#2dd4bf"), 1.5f);
                    DrawArc(c, rad, Mathf.Pi - 0.9f, Mathf.Pi + 0.9f, 16, Color.FromHtml("#2dd4bf"), 1.5f);
                }
                break;

            case ModuleType.ShuttleBay:
                DrawRect(new Rect2(bx + 14, by + 18, bw - 28, bh - 36), new Color(0.98f, 0.8f, 0.08f, 0.45f), false, 2f);
                if (_sim.ActiveExpeditions.Count == 0)
                {
                    Vector2[] hull =
                    {
                        new(c.X, by + 36f),
                        new(c.X + 26f, c.Y + 26f),
                        new(c.X + 14f, c.Y + 42f),
                        new(c.X - 14f, c.Y + 42f),
                        new(c.X - 26f, c.Y + 26f)
                    };
                    DrawColoredPolygon(hull, Color.FromHtml("#cbd5e1"));
                    DrawCircle(c + new Vector2(0, -4), 7f, Color.FromHtml("#0284c7"));
                }
                break;

            case ModuleType.WarpDrive:
                foreach (float sx in new[] { bx + 12f, bx + bw - 34f })
                {
                    Rect2 coil = new(sx, by + 18f, 22f, bh - 36f);
                    DrawRect(coil, Color.FromHtml("#2e1065"));
                    DrawRect(coil, Color.FromHtml("#a855f7"), false, 2f);
                }
                if (powered)
                {
                    DrawCircle(c, 28f, new Color(0.66f, 0.33f, 0.97f, 0.4f + pulse * 0.35f));
                    DrawCircle(c, 12f, Color.FromHtml("#f5d0fe"));
                }
                break;
        }
    }
}
