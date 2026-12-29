using System;
using System.Linq;
using Godot;
using SpaceshipSurvival2D.Core;
using SpaceshipSurvival2D.Data;

namespace SpaceshipSurvival2D.World;

public partial class CameraController : Camera2D
{
    [Export] public NodePath SimulationPath { get; set; } = new("../SimulationManager");

    private SimulationManager _sim = null!;
    private bool _dragging;
    private bool _dragConfirmed;
    private Vector2 _dragStartPos;
    private Vector2 _lastMousePos;
    private float _targetZoom = 0.95f;

    public const float MinZoom = 0.45f;
    public const float MaxZoom = 2.80f;

    public int ZoomPercent => Mathf.RoundToInt(_targetZoom * 100f);
    public event Action<int>? ZoomChanged;
    public event Action<string>? HotkeyTriggered;

    public override void _Ready()
    {
        InputBindings.EnsureDefaultActions();
        _sim = GetNode<SimulationManager>(SimulationPath);
        _sim.FocusWorldRequested += OnFocusWorld;
        CenterOnShip();
    }

    public override void _ExitTree()
    {
        if (_sim != null) _sim.FocusWorldRequested -= OnFocusWorld;
    }

    public void CenterOnShip()
    {
        _sim?.SetFollowPawn(null);
        Position = new Vector2(
            ShipBlueprint.MapWidth * ShipBlueprint.TileSize * 0.5f,
            ShipBlueprint.MapHeight * ShipBlueprint.TileSize * 0.5f
        );
        SetZoomImmediate(0.92f);
    }

    public void ZoomBy(float factor, bool towardCursor = false)
    {
        float next = Mathf.Clamp(_targetZoom * factor, MinZoom, MaxZoom);
        if (Mathf.IsEqualApprox(next, _targetZoom)) return;

        if (towardCursor)
        {
            Vector2 before = GetGlobalMousePosition();
            _targetZoom = next;
            Zoom = new Vector2(next, next);
            Vector2 after = GetGlobalMousePosition();
            Position += before - after;
        }
        else
        {
            _targetZoom = next;
        }
        ZoomChanged?.Invoke(ZoomPercent);
    }

    public void ResetZoom()
    {
        _targetZoom = 1.0f;
        ZoomChanged?.Invoke(ZoomPercent);
    }

    private void SetZoomImmediate(float val)
    {
        _targetZoom = Mathf.Clamp(val, MinZoom, MaxZoom);
        Zoom = new Vector2(_targetZoom, _targetZoom);
        ZoomChanged?.Invoke(ZoomPercent);
    }

    private void OnFocusWorld(Vector2 worldPos)
    {
        Position = worldPos;
        if (_targetZoom < 1.25f)
        {
            _targetZoom = 1.25f;
            ZoomChanged?.Invoke(ZoomPercent);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        if (!Mathf.IsEqualApprox(Zoom.X, _targetZoom))
        {
            float z = Mathf.Lerp(Zoom.X, _targetZoom, Mathf.Min(1f, dt * 14f));
            Zoom = new Vector2(z, z);
        }

        if (!_sim.GameStarted || _sim.BriefingPending) return;

        // Unified 4-directional pan: WASD, Arrow Keys, Gamepad Left Stick & D-Pad (Steam Deck ready)
        Vector2 pan = Input.GetVector("cam_left", "cam_right", "cam_up", "cam_down");
        if (pan.LengthSquared() > 0.01f)
        {
            if (_sim.FollowPawnId != null) _sim.SetFollowPawn(null);
            Position += pan * (560f / Zoom.X) * dt;
        }
        else if (_sim.FollowPawnId != null)
        {
            var p = _sim.Pawns.FirstOrDefault(x => x.Id == _sim.FollowPawnId);
            if (p != null)
            {
                Vector2 target = p.TilePosition * ShipBlueprint.TileSize;
                Position = Position.Lerp(target, Mathf.Min(1f, dt * 7f));
            }
        }

        // Smooth continuous Gamepad Right Stick / L2-R2 Trigger zoom
        float joyZoomAxis = Input.GetJoyAxis(0, JoyAxis.TriggerRight) - Input.GetJoyAxis(0, JoyAxis.TriggerLeft);
        float rightStickY = -Input.GetJoyAxis(0, JoyAxis.RightY);
        if (Mathf.Abs(rightStickY) > 0.25f) joyZoomAxis += rightStickY;
        if (Mathf.Abs(joyZoomAxis) > 0.25f)
        {
            ZoomBy(1f + joyZoomAxis * dt * 1.4f, towardCursor: false);
        }

        // Gamepad Shoulder buttons for simulation speed
        if (Input.IsActionJustPressed("sim_speed_up")) _sim.SetSpeed(_sim.Speed + 1);
        if (Input.IsActionJustPressed("sim_speed_down")) _sim.SetSpeed(_sim.Speed - 1);
        if (Input.IsActionJustPressed("cam_center")) CenterOnShip();

        Position = new Vector2(
            Mathf.Clamp(Position.X, -260f, ShipBlueprint.MapWidth * ShipBlueprint.TileSize + 260f),
            Mathf.Clamp(Position.Y, -220f, ShipBlueprint.MapHeight * ShipBlueprint.TileSize + 220f)
        );
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_sim.GameStarted || _sim.BriefingPending) return;

        if (@event.IsActionPressed("sim_pause"))
        {
            _sim.TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Quoteleft: _sim.SetSpeed(1); break; // 0.5x tactical
                case Key.Key1: _sim.SetSpeed(2); break;      // 1x
                case Key.Key2: _sim.SetSpeed(3); break;      // 2x
                case Key.Key3: _sim.SetSpeed(4); break;      // 3x
                case Key.Plus:
                case Key.Equal:
                case Key.KpAdd:
                case Key.E:
                    ZoomBy(1.18f, towardCursor: false);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Minus:
                case Key.KpSubtract:
                case Key.Q:
                    ZoomBy(0.84f, towardCursor: false);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Key0:
                case Key.Kp0:
                    ResetZoom();
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.B:
                    HotkeyTriggered?.Invoke("build");
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.G:
                    HotkeyTriggered?.Invoke("crew");
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.T:
                    HotkeyTriggered?.Invoke("tech");
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.R:
                    HotkeyTriggered?.Invoke("radar");
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.M:
                    HotkeyTriggered?.Invoke("expedition");
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.F:
                    HotkeyTriggered?.Invoke("follow");
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Tab:
                    HotkeyTriggered?.Invoke("cycle");
                    GetViewport().SetInputAsHandled();
                    break;
            }
        }
        else if (@event is InputEventMagnifyGesture magnify)
        {
            ZoomBy(magnify.Factor, towardCursor: true);
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventPanGesture panGesture)
        {
            if (_sim.FollowPawnId != null) _sim.SetFollowPawn(null);
            Position += panGesture.Delta * (18f / Zoom.X);
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventMouseButton btn)
        {
            if (btn.ButtonIndex is MouseButton.Middle or MouseButton.Right or MouseButton.Left)
            {
                if (btn.Pressed)
                {
                    _dragging = true;
                    _dragConfirmed = btn.ButtonIndex == MouseButton.Middle;
                    _dragStartPos = btn.Position;
                    _lastMousePos = btn.Position;
                }
                else
                {
                    _dragging = false;
                    _dragConfirmed = false;
                }
            }
            else if (btn.Pressed && (btn.ButtonIndex == MouseButton.WheelUp || btn.ButtonIndex == MouseButton.WheelDown))
            {
                float factor = btn.ButtonIndex == MouseButton.WheelUp ? 1.14f : 0.87f;
                ZoomBy(factor, towardCursor: true);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseMotion motion && _dragging)
        {
            if (!_dragConfirmed && motion.Position.DistanceTo(_dragStartPos) > 6f)
            {
                _dragConfirmed = true;
                _lastMousePos = motion.Position;
                return;
            }
            if (!_dragConfirmed) return;

            Vector2 delta = motion.Position - _lastMousePos;
            _lastMousePos = motion.Position;
            if (delta.Length() > 0.5f)
            {
                if (_sim.FollowPawnId != null) _sim.SetFollowPawn(null);
                Position -= delta / Zoom.X;
            }
        }
    }
}
