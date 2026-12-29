using System;
using System.Collections.Generic;
using Godot;
using SpaceshipSurvival2D.Core;
using SpaceshipSurvival2D.Data;
using SpaceshipSurvival2D.UI;

namespace SpaceshipSurvival2D.World;

public partial class ColonistPawn : Node2D
{
    private const string CrewSheetPath = "res://assets/sprites/crew_spritesheet_4x6.png";
    private const string CrewTintShaderPath = "res://assets/shaders/crew_tint.gdshader";
    private const int CellSize = 256;

    private static Texture2D? _crewSheet;
    private static bool _crewSheetLoaded;
    private static Shader? _tintShader;
    private static bool _tintShaderLoaded;

    public PawnData Data { get; private set; } = new();
    public int PawnIndex { get; private set; }

    private SimulationManager _sim = null!;
    private ShipWorld _world = null!;
    private readonly List<Vector2I> _path = new();
    private readonly Random _rng = new();

    private CrewRole _lastRole;
    private CrewHealthStatus _lastHealth;
    private float _workTimer;
    private float _manualOrderTimer;
    private float _decisionCooldown;
    private bool _targetDirty = true;
    private string? _cachedDesiredRoomId;
    private Vector2I _cachedDesiredSpot;
    private string _cachedDesiredLabel = "";
    private PawnActivity _cachedDesiredMode = PawnActivity.Idle;

    private float _bobPhase;
    private Vector2 _facing = Vector2.Down;
    private float _sparkCooldown;
    private float _walkXpAccum;

    private static Texture2D? GetCrewSheet()
    {
        if (!AssetPolicy.UseExternalImages) return null;
        if (!_crewSheetLoaded)
        {
            _crewSheetLoaded = true;
            _crewSheet = UiTheme.LoadEventTexture(CrewSheetPath);
        }
        return _crewSheet;
    }

    private static Shader? GetTintShader()
    {
        if (!AssetPolicy.UseExternalImages) return null;
        if (!_tintShaderLoaded)
        {
            _tintShaderLoaded = true;
            if (ResourceLoader.Exists(CrewTintShaderPath))
            {
                _tintShader = GD.Load<Shader>(CrewTintShaderPath);
            }
        }
        return _tintShader;
    }

    public void Initialize(PawnData data, int index, SimulationManager sim, ShipWorld world)
    {
        Data = data;
        PawnIndex = index;
        _sim = sim;
        _world = world;
        _lastRole = data.Role;
        _lastHealth = data.Health;
        _bobPhase = index * 1.1f;
        _workTimer = (index % 5) * 0.35f;
        _decisionCooldown = (index % 7) * 0.05f;
        _targetDirty = true;
        Position = Data.TilePosition * ShipBlueprint.TileSize;
        Name = data.Id;

        if (AssetPolicy.UseExternalImages)
        {
            var shader = GetTintShader();
            if (shader != null)
            {
                var mat = new ShaderMaterial { Shader = shader };
                mat.SetShaderParameter("tint_color", ModuleCatalog.Roles[Data.Role].UniformColor);
                mat.SetShaderParameter("tint_strength", 0.14f);
                Material = mat;
            }
        }
    }

    public void MarkTargetDirty()
    {
        // Fix BUG-08: immediately cancel stale manual move orders if role or health status changed!
        if (Data.Role != _lastRole || Data.Health != _lastHealth)
        {
            _manualOrderTimer = 0f;
            _workTimer = 0f;
            _lastRole = Data.Role;
            _lastHealth = Data.Health;
        }
        _targetDirty = true;

        if (AssetPolicy.UseExternalImages && Material is ShaderMaterial mat)
        {
            mat.SetShaderParameter("tint_color", ModuleCatalog.Roles[Data.Role].UniformColor);
        }
    }

    /// <summary>
    /// Orders this colonist to walk along the 4-directional A* grid to a specific walkable tile.
    /// </summary>
    public bool OrderMoveTo(Vector2I goalTile)
    {
        if (Data.Role == CrewRole.Expedition || Data.IsInjured) return false;
        Vector2I curTile = new(Mathf.FloorToInt(Data.TilePosition.X), Mathf.FloorToInt(Data.TilePosition.Y));
        var newPath = _sim.Pathfinder.FindPath(curTile, goalTile);
        if (newPath.Count == 0 && curTile != goalTile) return false;

        _path.Clear();
        _path.AddRange(newPath);
        Data.TargetRoomId = _sim.Grid[goalTile.X, goalTile.Y].RoomId;
        Data.Activity = _path.Count > 0 ? PawnActivity.Moving : PawnActivity.Idle;
        Data.ActivityLabel = LocalizationService.Bi("Manuel konuma ilerliyor", "Moving to ordered tile");
        _manualOrderTimer = 8.0f;
        _workTimer = 3.0f;
        QueueRedraw();
        return true;
    }

    public void StepSimulation(float dt, float speedMult)
    {
        if (Data.Role == CrewRole.Expedition)
        {
            Visible = false;
            Data.Activity = PawnActivity.Expedition;
            Data.ActivityLabel = LocalizationService.Bi("Dış keşif görevinde", "Deployed on shuttle");
            return;
        }
        Visible = true;

        float simDt = dt * speedMult;
        if (simDt <= 0f)
        {
            QueueRedraw();
            return;
        }

        if (_manualOrderTimer > 0f)
        {
            _manualOrderTimer = Mathf.Max(0f, _manualOrderTimer - simDt);
        }

        _decisionCooldown -= simDt;
        if (_manualOrderTimer <= 0f && (_targetDirty || (_path.Count == 0 && _workTimer <= 0f) || _decisionCooldown <= 0f))
        {
            _targetDirty = false;
            _decisionCooldown = 0.45f;
            ChooseTargetZeroAlloc(out _cachedDesiredRoomId, out _cachedDesiredSpot, out _cachedDesiredLabel, out _cachedDesiredMode);

            bool roomChanged = _cachedDesiredRoomId != null && _cachedDesiredRoomId != Data.TargetRoomId;
            if (roomChanged || (_path.Count == 0 && _workTimer <= 0f))
            {
                Vector2 spotCenter = new(_cachedDesiredSpot.X + 0.5f, _cachedDesiredSpot.Y + 0.5f);
                bool alreadyThere = _cachedDesiredRoomId != null &&
                                    Data.TargetRoomId == _cachedDesiredRoomId &&
                                    Data.TilePosition.DistanceTo(spotCenter) < 0.85f;

                if (!alreadyThere)
                {
                    Vector2I curTile = new(Mathf.FloorToInt(Data.TilePosition.X), Mathf.FloorToInt(Data.TilePosition.Y));
                    _path.Clear();
                    _path.AddRange(_sim.Pathfinder.FindPath(curTile, _cachedDesiredSpot));
                    Data.TargetRoomId = _cachedDesiredRoomId;
                    Data.Activity = _path.Count > 0 ? PawnActivity.Moving : _cachedDesiredMode;
                    Data.ActivityLabel = _cachedDesiredLabel;
                    _workTimer = 1.6f + (PawnIndex % 5) * 0.45f;
                }
                else
                {
                    Data.Activity = _cachedDesiredMode;
                    Data.ActivityLabel = _cachedDesiredLabel;
                    _workTimer = 2.0f + (PawnIndex % 4) * 0.5f;
                }
            }
        }

        if (_path.Count > 0)
        {
            Vector2 nextTarget = new(_path[0].X + 0.5f, _path[0].Y + 0.5f);
            Vector2 delta = nextTarget - Data.TilePosition;
            float dist = delta.Length();
            float effSpeed = Data.IsInjured ? Data.Speed * 0.62f : Data.CryoDazeHours > 0 ? Data.Speed * 0.80f : Data.Speed;
            float step = effSpeed * simDt;

            if (dist <= step || dist < 0.02f)
            {
                Data.TilePosition = nextTarget;
                _path.RemoveAt(0);
                if (_path.Count == 0)
                {
                    Data.Activity = _manualOrderTimer > 0f ? PawnActivity.Idle : _cachedDesiredMode;
                    Data.ActivityLabel = _manualOrderTimer > 0f
                        ? LocalizationService.Bi("Emir konumunda bekliyor", "Holding ordered position")
                        : _cachedDesiredLabel;
                    if (_manualOrderTimer <= 0f && _cachedDesiredMode != PawnActivity.Idle)
                    {
                        _facing = Vector2.Down;
                    }
                }
            }
            else
            {
                _facing = SnapCardinal(delta);
                Data.TilePosition += (delta / dist) * step;
                _bobPhase += simDt * 12f;
                Data.Activity = PawnActivity.Moving;
                _walkXpAccum += step;
                if (_walkXpAccum >= 1.0f)
                {
                    float chunk = Mathf.Floor(_walkXpAccum);
                    _walkXpAccum -= chunk;
                    _sim.RegisterMovementDexXp(Data, chunk);
                }
            }
        }
        else
        {
            _workTimer -= simDt * 0.55f;
            _bobPhase += simDt * 3f;

            _sparkCooldown -= simDt;
            if (_sparkCooldown <= 0f)
            {
                if (Data.Activity == PawnActivity.Building)
                {
                    _world.SpawnSparks(Data.TilePosition + _facing * 0.28f, Color.FromHtml("#facc15"), 2);
                    _sparkCooldown = 0.25f;
                }
                else if (Data.Activity == PawnActivity.Repairing)
                {
                    _world.SpawnSparks(Data.TilePosition + _facing * 0.28f, Color.FromHtml("#38bdf8"), 2);
                    _sparkCooldown = 0.25f;
                }
                else if (Data.Activity == PawnActivity.Healing)
                {
                    _world.SpawnSparks(Data.TilePosition + new Vector2(0, -0.2f), Color.FromHtml("#4ade80"), 1);
                    _sparkCooldown = 0.5f;
                }
            }
        }

        Position = Data.TilePosition * ShipBlueprint.TileSize;
        QueueRedraw();
    }

    private static Vector2 SnapCardinal(Vector2 v)
    {
        if (Mathf.Abs(v.X) >= Mathf.Abs(v.Y))
            return v.X < 0f ? Vector2.Left : Vector2.Right;
        return v.Y < 0f ? Vector2.Up : Vector2.Down;
    }

    private int GetDirectionColumn()
    {
        if (Mathf.Abs(_facing.X) >= Mathf.Abs(_facing.Y))
            return _facing.X < 0f ? 1 : 2;
        return _facing.Y < 0f ? 3 : 0;
    }

    private int GetVariantRow()
    {
        return Data.Role switch
        {
            CrewRole.Entertainment => 0,
            CrewRole.Repair or CrewRole.Building or CrewRole.Scavenging or CrewRole.Purification or CrewRole.Farming => 1,
            CrewRole.Medic or CrewRole.Research => 2,
            CrewRole.Security or CrewRole.Expedition => 5,
            _ => (PawnIndex % 4 == 0) ? 0 : 4
        };
    }

    /// <summary>
    /// Spreads workers across distinct work spots within a room using role-ordinal slot assignment (fixes BUG-08 overlap).
    /// </summary>
    private Vector2I PickSpreadSpot(ShipRoom room)
    {
        if (room.WorkSpots.Count == 0)
            return room.Bounds.Position + room.Bounds.Size / 2;

        int ordinal = 0;
        var pawns = _sim.Pawns;
        for (int i = 0; i < pawns.Count; i++)
        {
            var other = pawns[i];
            if (other.Id == Data.Id) break;
            if ((Data.IsInjured && other.IsInjured) || (!Data.IsInjured && !other.IsInjured && other.Role == Data.Role))
            {
                ordinal++;
            }
        }
        return room.WorkSpots[ordinal % room.WorkSpots.Count];
    }

    /// <summary>
    /// Zero-LINQ, zero-allocation target selection for 60 FPS stability at high colonist counts.
    /// </summary>
    private void ChooseTargetZeroAlloc(out string? roomId, out Vector2I spot, out string label, out PawnActivity mode)
    {
        var rooms = _sim.Rooms;
        bool en = LocalizationService.CurrentLanguage == "en";

        // 0. Injured colonists seek Medbay (or CryoBay if no active Medbay)
        if (Data.IsInjured)
        {
            ShipRoom? medbay = null;
            ShipRoom? cryo = null;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Type == ModuleType.Medbay && rooms[i].Status == ModuleStatus.Active) medbay = rooms[i];
                if (rooms[i].Id == "cryo_core") cryo = rooms[i];
            }
            var dest = medbay ?? cryo;
            if (dest != null)
            {
                roomId = dest.Id;
                spot = PickSpreadSpot(dest);
                label = medbay != null
                    ? (en ? "Recovering in Medbay" : "Revirde tedavi bekliyor")
                    : (en ? "Injured — Resting at Cryo" : "Yaralı — Revir Bekliyor");
                mode = PawnActivity.Recovering;
                return;
            }
        }

        if (Data.Role == CrewRole.Building)
        {
            int matchCount = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Status is ModuleStatus.UnderConstruction or ModuleStatus.Upgrading or ModuleStatus.Dismantling)
                    matchCount++;
            }
            if (matchCount > 0)
            {
                int pick = PawnIndex % matchCount;
                for (int i = 0; i < rooms.Count; i++)
                {
                    var r = rooms[i];
                    if (r.Status is ModuleStatus.UnderConstruction or ModuleStatus.Upgrading or ModuleStatus.Dismantling)
                    {
                        if (pick-- == 0)
                        {
                            roomId = r.Id;
                            spot = PickSpreadSpot(r);
                            string rName = ModuleCatalog.Modules[r.Type].GetLabel(LocalizationService.CurrentLanguage);
                            label = r.Status switch
                            {
                                ModuleStatus.Upgrading => en ? $"Upgrading {rName}" : $"{rName} yükseltiliyor",
                                ModuleStatus.Dismantling => en ? $"Dismantling {rName}" : $"{rName} sökülüyor",
                                _ => en ? $"Building {rName}" : $"{rName} inşa ediliyor"
                            };
                            mode = PawnActivity.Building;
                            return;
                        }
                    }
                }
            }
        }

        if (Data.Role == CrewRole.Repair)
        {
            ShipRoom? worst = null;
            float worstDur = 99.5f;
            ShipRoom? reactor = null;
            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                if ((r.Status is ModuleStatus.Active or ModuleStatus.Damaged) && r.Durability < worstDur)
                {
                    worstDur = r.Durability;
                    worst = r;
                }
                if (reactor == null && r.Type == ModuleType.Generator && r.Status == ModuleStatus.Active)
                    reactor = r;
            }
            if (worst != null)
            {
                roomId = worst.Id;
                spot = PickSpreadSpot(worst);
                string rName = ModuleCatalog.Modules[worst.Type].GetLabel(LocalizationService.CurrentLanguage);
                label = en ? $"Repairing {rName}" : $"{rName} onarılıyor";
                mode = PawnActivity.Repairing;
                return;
            }
            if (reactor != null)
            {
                roomId = reactor.Id;
                spot = PickSpreadSpot(reactor);
                label = en ? "Preventive hull check" : "Sistem bakım kontrolü";
                mode = PawnActivity.Working;
                return;
            }
        }

        var roleMeta = ModuleCatalog.Roles[Data.Role];
        if (roleMeta.TargetRoomType.HasValue)
        {
            ModuleType wanted = roleMeta.TargetRoomType.Value;
            int matchCount = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Type == wanted && rooms[i].Status == ModuleStatus.Active && rooms[i].PowerEnabled) matchCount++;
            }
            if (matchCount > 0)
            {
                int pick = PawnIndex % matchCount;
                for (int i = 0; i < rooms.Count; i++)
                {
                    var r = rooms[i];
                    if (r.Type == wanted && r.Status == ModuleStatus.Active && r.PowerEnabled && pick-- == 0)
                    {
                        roomId = r.Id;
                        spot = PickSpreadSpot(r);
                        (label, mode) = Data.Role switch
                        {
                            CrewRole.Medic => _sim.Injured.Total > 0
                                ? (en ? "Treating injured crew" : "Yaralı tedavi ediliyor", PawnActivity.Healing)
                                : (en ? "Medbay watch" : "Revir nöbetinde", PawnActivity.Working),
                            CrewRole.Research => _sim.IsAnyResearching
                                ? (en ? "Researching tech" : "Teknoloji araştırıyor", PawnActivity.Working)
                                : (en ? "Synthesizing medkits" : "Medkit sentezliyor", PawnActivity.Working),
                            CrewRole.Farming => (en ? "Tending hydroponics" : "Hidroponik bakım", PawnActivity.Working),
                            CrewRole.Scavenging => (en ? "Operating debris catcher" : "Enkaz çekim kontrolü", PawnActivity.Working),
                            CrewRole.Purification => (en ? "Running water filters" : "Su filtrelerini işletiyor", PawnActivity.Working),
                            CrewRole.Entertainment => (en ? "Hosting crew morale" : "Moral etkinliği", PawnActivity.Working),
                            CrewRole.Security => (en ? "Security patrol" : "Güvenlik nöbetinde", PawnActivity.Working),
                            _ => (en ? "On station" : "Görev başında", PawnActivity.Working)
                        };
                        return;
                    }
                }
            }
        }

        ShipRoom? rec = null;
        ShipRoom? bridge = null;
        for (int i = 0; i < rooms.Count; i++)
        {
            if (rec == null && rooms[i].Type == ModuleType.RecreationRoom && rooms[i].Status == ModuleStatus.Active) rec = rooms[i];
            if (bridge == null && rooms[i].Id == "bridge_core") bridge = rooms[i];
        }

        if (rec != null && PawnIndex % 3 == 0)
        {
            roomId = rec.Id;
            spot = PickSpreadSpot(rec);
            label = en ? "Resting in lounge" : "Dinlenme alanında mola";
            mode = PawnActivity.Resting;
            return;
        }
        if (bridge != null && PawnIndex % 5 == 0)
        {
            roomId = bridge.Id;
            spot = PickSpreadSpot(bridge);
            label = en ? "Bridge watch" : "Köprü gözetiminde";
            mode = PawnActivity.Idle;
            return;
        }

        int rx = _rng.Next(ShipBlueprint.CorridorXMin, ShipBlueprint.CorridorXMax + 1);
        int ry = _rng.NextDouble() < 0.5 ? ShipBlueprint.CorridorYTop : ShipBlueprint.CorridorYBottom;
        roomId = null;
        spot = new Vector2I(rx, ry);
        label = en ? "Corridor patrol" : "Koridorda devriye";
        mode = PawnActivity.Idle;
    }

    public override void _Draw()
    {
        if (Data.Role == CrewRole.Expedition) return;

        bool isSelected = _sim.SelectedKind == SelectionKind.Pawn && _sim.SelectedId == Data.Id;
        bool isHovered = _world.HoveredPawnId == Data.Id;
        bool moving = Data.Activity == PawnActivity.Moving;
        float bob = moving ? Mathf.Abs(Mathf.Sin(_bobPhase)) * -2.6f : Mathf.Sin(_bobPhase) * 0.45f;
        float tilt = moving ? Mathf.Sin(_bobPhase) * 0.065f : 0f;
        Vector2 o = new(0f, bob);
        Color roleColor = Data.IsInjured ? Color.FromHtml("#f87171") : ModuleCatalog.Roles[Data.Role].UniformColor;

        // Path preview line when selected
        if (isSelected && _path.Count > 0)
        {
            Vector2 prev = Vector2.Zero;
            Color pathCol = new(0.22f, 0.74f, 0.97f, 0.65f);
            for (int i = 0; i < _path.Count; i++)
            {
                var pt = _path[i];
                Vector2 nextLocal = new Vector2((pt.X + 0.5f) * ShipBlueprint.TileSize, (pt.Y + 0.5f) * ShipBlueprint.TileSize) - Position;
                DrawDashedLine(prev, nextLocal, pathCol, 2f, 5f);
                prev = nextLocal;
            }
            DrawArc(prev, 7f, 0f, Mathf.Tau, 20, pathCol, 2f, true);
        }

        // Selection / hover halo
        if (isSelected || isHovered)
        {
            DrawArc(new Vector2(0, 5), 14.5f, 0f, Mathf.Tau, 28,
                isSelected ? Color.FromHtml("#38bdf8") : new Color(1, 1, 1, 0.6f),
                isSelected ? 2.4f : 1.5f, true);
        }

        // Ground shadow
        DrawSetTransform(new Vector2(0, 10.5f), 0f, new Vector2(1.0f, 0.48f));
        DrawCircle(Vector2.Zero, 9.5f, new Color(0, 0, 0, 0.45f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Render external sprite sheet only if AssetPolicy allows; otherwise render crisp 4-directional procedural RimWorld colonist
        Texture2D? sheet = GetCrewSheet();
        if (sheet != null)
        {
            int col = GetDirectionColumn();
            int row = GetVariantRow();
            Rect2 src = new(col * CellSize, row * CellSize, CellSize, CellSize);
            const float drawSize = 36f;

            DrawSetTransform(new Vector2(0f, 10f + bob), tilt, Vector2.One);
            DrawTextureRectRegion(sheet, new Rect2(-drawSize * 0.5f, -drawSize + 3f, drawSize, drawSize), src, Colors.White);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        else
        {
            DrawProceduralRimWorldPawn(o, tilt, roleColor);
        }

        // Status indicator above pawn
        if (Data.IsInjured)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(_bobPhase * 2.5f);
            Vector2 c = o + new Vector2(0f, -22f);
            DrawCircle(c, 5.8f, new Color(0.15f, 0.03f, 0.05f, 0.9f));
            DrawRect(new Rect2(c.X - 1.5f, c.Y - 4f, 3f, 8f), new Color(0.97f, 0.25f, 0.25f, pulse));
            DrawRect(new Rect2(c.X - 4f, c.Y - 1.5f, 8f, 3f), new Color(0.97f, 0.25f, 0.25f, pulse));
        }
        else if (Data.CryoDazeHours > 0)
        {
            DrawCircle(o + new Vector2(9.5f, -18f), 3.4f, Color.FromHtml("#22d3ee"));
        }
        else if (Data.Activity is PawnActivity.Building or PawnActivity.Repairing or PawnActivity.Healing)
        {
            Color dot = Data.Activity switch
            {
                PawnActivity.Building => Color.FromHtml("#facc15"),
                PawnActivity.Repairing => Color.FromHtml("#fb923c"),
                _ => Color.FromHtml("#4ade80")
            };
            DrawCircle(o + new Vector2(10f, -18f), 3.4f, dot);
        }

        // Callsign & Level pill
        float camZoom = _world.CurrentCameraZoom;
        if (camZoom >= 0.85f || isSelected || isHovered || Data.IsInjured)
        {
            Font font = ThemeDB.FallbackFont;
            const int fontSize = 11;
            string tag = (isSelected || isHovered) ? $"{Data.Callsign} Lv.{Data.Level}" : Data.Callsign;
            Vector2 textSize = font.GetStringSize(tag, HorizontalAlignment.Left, -1, fontSize);
            float pillW = textSize.X + 18f;
            float pillX = -pillW * 0.5f;
            float pillY = 12.5f;
            Color pillBg = Data.IsInjured
                ? new Color(0.45f, 0.08f, 0.12f, 0.92f)
                : isSelected
                    ? new Color(0.05f, 0.45f, 0.56f, 0.92f)
                    : new Color(0.02f, 0.04f, 0.08f, 0.82f);
            DrawRect(new Rect2(pillX, pillY, pillW, 14f), pillBg);
            DrawCircle(new Vector2(pillX + 6.5f, pillY + 7f), 3.2f, roleColor);
            DrawString(font, new Vector2(pillX + 12f, pillY + 11f), tag,
                HorizontalAlignment.Left, pillW - 14f, fontSize, Colors.White);
        }
    }

    /// <summary>
    /// Procedural 4-directional RimWorld-style top-down colonist (capsule torso + floating round head + thick dark outline + role headgear).
    /// Zero external raster assets required.
    /// </summary>
    private void DrawProceduralRimWorldPawn(Vector2 offset, float tilt, Color roleColor)
    {
        Color outline = Color.FromHtml("#0b1120");
        Color suitBase = Data.Role switch
        {
            CrewRole.Medic => Color.FromHtml("#e2e8f0"),
            CrewRole.Research => Color.FromHtml("#ddd6fe"),
            CrewRole.Security => Color.FromHtml("#334155"),
            CrewRole.Entertainment => Color.FromHtml("#1e3a5f"),
            CrewRole.Idle => Color.FromHtml("#475569"),
            _ => roleColor.Darkened(0.28f)
        };
        Color suitTrim = roleColor;
        int dir = GetDirectionColumn(); // 0=Front, 1=Left, 2=Right, 3=Back

        DrawSetTransform(new Vector2(0f, 8f) + offset, tilt, Vector2.One);

        // --- Capsule Torso (no arms or legs) ---
        float torsoW = (dir is 1 or 2) ? 11.5f : 14.5f;
        float torsoH = 13.5f;
        Rect2 bodyOuter = new(-torsoW * 0.5f - 1.5f, -torsoH - 1.5f, torsoW + 3f, torsoH + 3f);
        Rect2 bodyInner = new(-torsoW * 0.5f, -torsoH, torsoW, torsoH);

        // Backpack / harness for side & back views
        if (dir == 1) // Facing Left -> pack on right
        {
            DrawRect(new Rect2(torsoW * 0.35f, -torsoH + 2f, 5f, 9f), outline);
            DrawRect(new Rect2(torsoW * 0.35f + 1f, -torsoH + 3f, 3f, 7f), suitTrim.Darkened(0.2f));
        }
        else if (dir == 2) // Facing Right -> pack on left
        {
            DrawRect(new Rect2(-torsoW * 0.35f - 5f, -torsoH + 2f, 5f, 9f), outline);
            DrawRect(new Rect2(-torsoW * 0.35f - 4f, -torsoH + 3f, 3f, 7f), suitTrim.Darkened(0.2f));
        }

        DrawRect(bodyOuter, outline);
        DrawRect(bodyInner, suitBase);

        // Suit details by facing direction
        if (dir == 0) // Front
        {
            // Shoulder rank / harness band
            DrawRect(new Rect2(-torsoW * 0.5f, -torsoH, torsoW, 3.2f), suitTrim);
            if (Data.Role == CrewRole.Medic)
            {
                DrawRect(new Rect2(-1.2f, -9f, 2.4f, 6f), Color.FromHtml("#ef4444"));
                DrawRect(new Rect2(-3f, -7.2f, 6f, 2.4f), Color.FromHtml("#ef4444"));
            }
            else
            {
                DrawRect(new Rect2(-2.2f, -8.5f, 4.4f, 5f), suitTrim.Lightened(0.2f));
            }
        }
        else if (dir == 3) // Back
        {
            DrawRect(new Rect2(-4.5f, -torsoH + 2.5f, 9f, 8.5f), outline);
            DrawRect(new Rect2(-3.5f, -torsoH + 3.5f, 7f, 6.5f), suitTrim.Darkened(0.18f));
        }
        else // Side stripe
        {
            DrawRect(new Rect2(-torsoW * 0.5f, -torsoH, torsoW, 3f), suitTrim);
        }

        // Bandage sash when injured
        if (Data.IsInjured)
        {
            DrawLine(new Vector2(-torsoW * 0.45f, -torsoH + 2f), new Vector2(torsoW * 0.45f, -2f), Color.FromHtml("#f8fafc"), 2.4f);
        }

        // --- Floating Round Head ---
        Vector2 headC = new(0f, -torsoH - 6.8f);
        DrawCircle(headC, 7.6f, outline);
        DrawCircle(headC, 6.2f, Data.SkinColor);

        // Hair / Role Headgear
        if (Data.Role == CrewRole.Security)
        {
            // Reinforced security helmet
            DrawArc(headC, 6.4f, Mathf.Pi, Mathf.Tau, 18, Color.FromHtml("#1e293b"), 3.2f);
            DrawCircle(headC + new Vector2(0f, -1.6f), 5.6f, Color.FromHtml("#334155"));
            if (dir == 0) DrawRect(new Rect2(-4.5f, headC.Y - 1.5f, 9f, 2.8f), Color.FromHtml("#ef4444"));
            else if (dir == 1) DrawRect(new Rect2(-6f, headC.Y - 1.5f, 4.5f, 2.8f), Color.FromHtml("#ef4444"));
            else if (dir == 2) DrawRect(new Rect2(1.5f, headC.Y - 1.5f, 4.5f, 2.8f), Color.FromHtml("#ef4444"));
        }
        else
        {
            if (dir == 3)
            {
                // Full back hair
                DrawCircle(headC, 5.9f, Data.HairColor);
            }
            else
            {
                // Top hair cap
                DrawCircle(headC + new Vector2(0f, -2.5f), 4.6f, Data.HairColor);

                // Eyes
                if (dir == 0)
                {
                    DrawCircle(headC + new Vector2(-2.2f, 0.4f), 1.15f, outline);
                    DrawCircle(headC + new Vector2(2.2f, 0.4f), 1.15f, outline);
                }
                else if (dir == 1)
                {
                    DrawCircle(headC + new Vector2(-3.2f, 0.4f), 1.15f, outline);
                }
                else if (dir == 2)
                {
                    DrawCircle(headC + new Vector2(3.2f, 0.4f), 1.15f, outline);
                }

                // Role visor / goggles / cap accent
                if (Data.Role is CrewRole.Repair or CrewRole.Building or CrewRole.Scavenging)
                {
                    float gx = dir == 1 ? -4.5f : dir == 2 ? 0.5f : -4.2f;
                    float gw = dir == 0 ? 8.4f : 4.2f;
                    DrawRect(new Rect2(gx, headC.Y - 4.2f, gw, 2.2f), Color.FromHtml("#facc15"));
                }
                else if (Data.Role == CrewRole.Research)
                {
                    float vx = dir == 1 ? -5.5f : dir == 2 ? 1.5f : -4.2f;
                    float vw = dir == 0 ? 8.4f : 4.0f;
                    DrawRect(new Rect2(vx, headC.Y - 1.2f, vw, 2.0f), new Color(0.75f, 0.52f, 0.99f, 0.85f));
                }
            }
        }

        // Cryo frost trim ring when thawing
        if (Data.CryoDazeHours > 0)
        {
            DrawArc(headC, 7.6f, 0f, Mathf.Tau, 18, new Color(0.13f, 0.83f, 0.93f, 0.65f), 1.4f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
