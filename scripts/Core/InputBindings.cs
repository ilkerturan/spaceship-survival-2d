using Godot;

namespace SpaceshipSurvival2D.Core;

/// <summary>
/// Registers unified keyboard + gamepad (Xbox, DualSense, Steam Deck) InputMap actions at startup.
/// </summary>
public static class InputBindings
{
    private static bool _registered;

    public static void EnsureDefaultActions()
    {
        if (_registered) return;
        _registered = true;

        // 4-Directional Camera Movement (WASD + Arrows + Gamepad Left Stick + D-Pad)
        AddAction("cam_up",
            PhysKey(Key.W), KeyEv(Key.Up),
            AxisEv(JoyAxis.LeftY, -1f), JoyBtn(JoyButton.DpadUp));
        AddAction("cam_down",
            PhysKey(Key.S), KeyEv(Key.Down),
            AxisEv(JoyAxis.LeftY, 1f), JoyBtn(JoyButton.DpadDown));
        AddAction("cam_left",
            PhysKey(Key.A), KeyEv(Key.Left),
            AxisEv(JoyAxis.LeftX, -1f), JoyBtn(JoyButton.DpadLeft));
        AddAction("cam_right",
            PhysKey(Key.D), KeyEv(Key.Right),
            AxisEv(JoyAxis.LeftX, 1f), JoyBtn(JoyButton.DpadRight));

        // Camera Zoom (Keyboard + Gamepad Right Stick Y + L2/R2 Triggers)
        AddAction("cam_zoom_in",
            KeyEv(Key.Plus), KeyEv(Key.Equal), KeyEv(Key.KpAdd), PhysKey(Key.E),
            AxisEv(JoyAxis.RightY, -1f), AxisEv(JoyAxis.TriggerRight, 1f));
        AddAction("cam_zoom_out",
            KeyEv(Key.Minus), KeyEv(Key.KpSubtract), PhysKey(Key.Q),
            AxisEv(JoyAxis.RightY, 1f), AxisEv(JoyAxis.TriggerLeft, 1f));
        AddAction("cam_center",
            PhysKey(Key.C), KeyEv(Key.Home), JoyBtn(JoyButton.RightStick));

        // Simulation Speed & Pause (Keyboard + Gamepad Start / L1 / R1)
        AddAction("sim_pause", KeyEv(Key.Space), JoyBtn(JoyButton.Start));
        AddAction("sim_speed_down", JoyBtn(JoyButton.LeftShoulder));
        AddAction("sim_speed_up", JoyBtn(JoyButton.RightShoulder));
    }

    private static void AddAction(string name, params InputEvent[] events)
    {
        if (!InputMap.HasAction(name))
        {
            InputMap.AddAction(name, 0.22f);
        }
        foreach (var ev in events)
        {
            InputMap.ActionAddEvent(name, ev);
        }
    }

    private static InputEventKey PhysKey(Key k) => new() { PhysicalKeycode = k };
    private static InputEventKey KeyEv(Key k) => new() { Keycode = k };
    private static InputEventJoypadMotion AxisEv(JoyAxis axis, float val) => new() { Axis = axis, AxisValue = val };
    private static InputEventJoypadButton JoyBtn(JoyButton btn) => new() { ButtonIndex = btn };
}
