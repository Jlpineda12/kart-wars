using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public enum KartControlScheme
{
    Auto,            // solo: every keyboard key set + every gamepad/joystick
    Gamepad,         // one specific gamepad / joystick (split-screen)
    KeyboardWASD,    // left half of the keyboard (split-screen)
    KeyboardArrows   // right half of the keyboard (split-screen)
}

/// Reads human input from any device and feeds the VehicleController.
///
/// Gamepad layout (Xbox / PlayStation / Switch Pro / generic):
///   Accelerate  A / Cross (Switch: A)   or  RT / R2 / ZR
///   Brake       B / Circle (Switch: B)  or  LT / L2 / ZL
///   Steer       Left stick or D-pad
///   Hop / Drift RB / R1 / R
///   Item        LB / L1 / L, X / Square
///   Pit stop    Y / Triangle (Switch: X), D-pad down or R3
///   Respawn     View / Share / -        Pause: Menu / Options / +
/// Keyboard (solo): WASD or arrows, Space/Shift drift, E/Q item, R respawn, Esc pause.
[RequireComponent(typeof(VehicleController))]
public class KartInputHandler : MonoBehaviour
{
    [Header("Multijugador Local (Split-Screen)")]
    [Tooltip("-1 = any controller / keyboard (solo). >= 0 = specific gamepad index (legacy).")]
    public int assignedGamepadIndex = -1;
    public bool allowKeyboard = true;
    public KartControlScheme scheme = KartControlScheme.Auto;
    [System.NonSerialized] public InputDevice assignedDevice;

    [Header("Feel")]
    [Range(0f, 0.4f)] public float stickDeadzone = 0.15f;
    [Tooltip("1 = linear, >1 = finer control near the centre of the stick")]
    [Range(1f, 2.5f)] public float stickResponseCurve = 1.35f;
    public float digitalSteerRise = 8f;    // keyboard / d-pad: 0 → full lock in ~0.12 s
    public float digitalSteerFall = 14f;

    public bool PausePressed { get; private set; }
    /// B / Circle / brake key pressed this frame (closes the pause menu).
    public bool BackPressed { get; private set; }
    bool backWasPressed;
    public Gamepad ActiveGamepad { get; private set; }
    public string ControlHint { get; private set; } = "";
    /// Button names for on-screen prompts (pit stop / team radio), matching the device in use.
    public string PitButton { get; private set; } = "F";
    /// One-frame menu edges (pit tyre window): left / right / confirm.
    public bool MenuLeft { get; private set; }
    public bool MenuRight { get; private set; }
    public bool MenuConfirm { get; private set; }
    public string ConfirmButton { get; private set; } = "W";
    /// The player's real throttle / brake (the pit crew overrides vehicle.throttleHeld while the kart sits in the box).
    /// Test flag -kwlookback: hold the rear view.
    public static bool ForceLookBack;
    public bool RawThrottle { get; private set; }
    /// Pit combo (fighting-game style): one-frame direction edges and the two attack buttons.
    public bool MenuUp { get; private set; }
    public bool MenuDown { get; private set; }
    public bool PunchPressed { get; private set; }
    public bool KickPressed { get; private set; }
    public string PunchButton { get; private set; } = "SPACE";
    public string KickButton { get; private set; } = "E";
    float menuYPrev; bool punchPrev, kickPrev;
    float menuXPrev; bool confirmPrev;
    public string TalkButton { get; private set; } = "V";

    VehicleController vehicle;
    KartRumble rumble;
    float digitalSteer;
    bool driftWasPressed, useItemWasPressed, resetWasPressed, pauseWasPressed, pitWasPressed;
    int quickWasPressed;

    struct Frame
    {
        public bool throttle, brake, drift, item, reset, pause, pit, talk, look;
        public bool punch, kick;     // pit combo buttons (A / Cross or Space, X / Square or E)
        public float vertical;       // pit combo up / down (stick, d-pad, W / S, arrows)
        public int quick;            // 1..4 quick radio message held
        public float analogSteer;    // already deadzoned / curved
        public float digitalSteer;   // -1, 0, 1 (keyboard, d-pad)
    }

    void Awake()
    {
        vehicle = GetComponent<VehicleController>();
        rumble  = GetComponent<KartRumble>();
        if (assignedGamepadIndex >= 0 && scheme == KartControlScheme.Auto)
            scheme = KartControlScheme.Gamepad;
    }

    public void AssignDevice(KartControlScheme newScheme, InputDevice device)
    {
        scheme = newScheme;
        assignedDevice = device;
        ActiveGamepad = device as Gamepad;
        if (rumble == null) rumble = GetComponent<KartRumble>();
        if (rumble != null) rumble.targetPad = ActiveGamepad;
        LightUp(ActiveGamepad);
    }

    void Update()
    {
        var f = new Frame();

        switch (scheme)
        {
            case KartControlScheme.Auto:
                if (allowKeyboard) ReadKeyboard(ref f, true, true);
                foreach (var pad in Gamepad.all) ReadGamepad(ref f, pad);
                foreach (var joy in Joystick.all) ReadJoystick(ref f, joy);
                ActiveGamepad = Gamepad.current;
                ControlHint = ActiveGamepad != null && ActiveGamepad.lastUpdateTime > LastKeyboardTime()
                    ? PadHint(ActiveGamepad) : "W/S drive | A/D steer | SPACE drift | E item | C look back | F pit | V radio | 1-4 messages | R respawn";
                break;

            case KartControlScheme.Gamepad:
                Gamepad gp = assignedDevice as Gamepad;
                if (gp == null && assignedDevice == null && assignedGamepadIndex >= 0 && assignedGamepadIndex < Gamepad.all.Count)
                    gp = Gamepad.all[assignedGamepadIndex];
                if (gp != null) { ReadGamepad(ref f, gp); ActiveGamepad = gp; ControlHint = PadHint(gp); }
                else if (assignedDevice is Joystick js) { ReadJoystick(ref f, js); ControlHint = "Stick steer | Trigger drive"; }
                break;

            case KartControlScheme.KeyboardWASD:
                ReadKeyboard(ref f, true, false);
                ControlHint = "W/S | A/D | SPACE drift | E item | C look back | F pit | V radio | 1-4 messages | R respawn";
                break;

            case KartControlScheme.KeyboardArrows:
                ReadKeyboard(ref f, false, true);
                ControlHint = "Arrows | R-SHIFT drift | ENTER item | , look back | . pit | M radio | 7-0 messages | BACKSPACE respawn";
                break;
        }

        bool padActive = scheme == KartControlScheme.Gamepad
            || (scheme == KartControlScheme.Auto && ActiveGamepad != null && ActiveGamepad.lastUpdateTime > LastKeyboardTime());
        PitButton  = padActive ? PadPitName(ActiveGamepad) : scheme == KartControlScheme.KeyboardArrows ? "." : "F";
        ConfirmButton = padActive ? (ActiveGamepad != null && ActiveGamepad.GetType().Name.Contains("DualS") ? "CROSS" : "A") : scheme == KartControlScheme.KeyboardArrows ? "UP" : "W";
        bool ps = padActive && IsPlayStation(ActiveGamepad), sw = padActive && ActiveGamepad != null && IsSwitchPad(ActiveGamepad);
        bool arrowKeys = scheme == KartControlScheme.KeyboardArrows;
        if (ps) ConfirmButton = "CROSS";
        PunchButton = padActive ? (ps ? "CROSS" : "A") : arrowKeys ? "R-SHIFT" : "SPACE";
        KickButton  = padActive ? (ps ? "SQUARE" : sw ? "Y" : "X") : arrowKeys ? "ENTER" : "E";
        MenuUp = f.vertical > 0.5f && menuYPrev <= 0.5f;
        MenuDown = f.vertical < -0.5f && menuYPrev >= -0.5f;
        menuYPrev = f.vertical;
        PunchPressed = f.punch && !punchPrev && !KartGameModeManager.GamePaused; punchPrev = f.punch;
        KickPressed = f.kick && !kickPrev && !KartGameModeManager.GamePaused; kickPrev = f.kick;
        float mx = Mathf.Abs(f.analogSteer) > 0.5f ? f.analogSteer : f.digitalSteer;
        MenuLeft = mx < -0.5f && menuXPrev >= -0.5f;
        MenuRight = mx > 0.5f && menuXPrev <= 0.5f;
        menuXPrev = mx;
        bool confirm = f.throttle || f.item;
        MenuConfirm = confirm && !confirmPrev;
        confirmPrev = confirm;
        TalkButton = padActive ? "D-PAD UP" : scheme == KartControlScheme.KeyboardArrows ? "M" : "V";

        if (rumble != null && rumble.targetPad != ActiveGamepad) rumble.targetPad = ActiveGamepad;
        if (ActiveGamepad != litPad) LightUp(ActiveGamepad);

        // Digital steering ramps in so keyboard/d-pad feel smooth instead of twitchy
        float target = f.digitalSteer;
        float rate = (Mathf.Abs(target) > Mathf.Abs(digitalSteer) && Mathf.Sign(target) == Mathf.Sign(digitalSteer)) || digitalSteer == 0f
            ? digitalSteerRise : digitalSteerFall;
        if (target != 0f && Mathf.Sign(target) != Mathf.Sign(digitalSteer) && digitalSteer != 0f) digitalSteer = 0f; // instant direction change
        digitalSteer = Mathf.MoveTowards(digitalSteer, target, rate * Time.deltaTime);

        float steer = Mathf.Abs(f.analogSteer) >= Mathf.Abs(digitalSteer) ? f.analogSteer : digitalSteer;

        bool driftDown   = f.drift && !driftWasPressed;
        bool useItemDown = f.item && !useItemWasPressed;
        bool resetDown   = f.reset && !resetWasPressed;
        bool pitDown     = f.pit && !pitWasPressed;
        pitWasPressed    = f.pit;
        int quickDown    = f.quick != 0 && quickWasPressed == 0 ? f.quick : 0;
        quickWasPressed  = f.quick;
        vehicle.radioTalkHeld = f.talk;
        vehicle.lookBackHeld = (f.look || ForceLookBack) && !KartGameModeManager.GamePaused;
        if (quickDown != 0) vehicle.quickChat = quickDown;
        PausePressed     = f.pause && !pauseWasPressed;
        driftWasPressed = f.drift; useItemWasPressed = f.item; resetWasPressed = f.reset; pauseWasPressed = f.pause;
        BackPressed = f.brake && !backWasPressed;
        backWasPressed = f.brake;
        RawThrottle = f.throttle && !KartGameModeManager.GamePaused;

        // Pause menu open (online the race goes on): the kart gets no input while you navigate
        if (KartGameModeManager.GamePaused)
        {
            vehicle.throttleHeld = vehicle.brakeHeld = vehicle.driftHeld = false;
            vehicle.steerInput = 0f;
            vehicle.driftPressed = vehicle.useItemPressed = vehicle.resetPressed = false;
            vehicle.useItemHeld = false;
            vehicle.radioTalkHeld = false;
            return;
        }
        // Pit requests also work while locked (relay: call your team-mate in from the pit wall)
        vehicle.pitPressed = vehicle.pitPressed || pitDown;

        if (vehicle.inputLocked)
        {
            // During the countdown only the throttle counts (rocket start timing)
            vehicle.throttleHeld   = f.throttle;
            vehicle.brakeHeld      = false;
            vehicle.steerInput     = 0f;
            vehicle.driftHeld      = false;
            vehicle.driftPressed   = false;
            vehicle.useItemPressed = false;
            vehicle.useItemHeld    = false;
            vehicle.resetPressed   = false;
            return;
        }

        vehicle.throttleHeld   = f.throttle;
        vehicle.brakeHeld      = f.brake;
        vehicle.steerInput     = Mathf.Clamp(steer, -1f, 1f);
        vehicle.driftPressed   = vehicle.driftPressed || driftDown;   // consumed by the vehicle
        vehicle.driftHeld      = f.drift;
        vehicle.handbrakeHeld  = false;
        vehicle.useItemPressed = useItemDown;
        vehicle.useItemHeld    = f.item;
        vehicle.resetPressed   = vehicle.resetPressed || resetDown;
    }

    // ── Devices ────────────────────────────────────────────────
    void ReadKeyboard(ref Frame f, bool left, bool right)
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (left)
        {
            f.throttle |= kb.wKey.isPressed;
            f.brake    |= kb.sKey.isPressed;
            if (kb.aKey.isPressed) f.digitalSteer -= 1f;
            if (kb.dKey.isPressed) f.digitalSteer += 1f;
            f.drift |= kb.spaceKey.isPressed || kb.leftShiftKey.isPressed;
            f.item  |= kb.eKey.isPressed || kb.qKey.isPressed;
            f.reset |= kb.rKey.isPressed;
            f.pit   |= kb.fKey.isPressed;
            f.talk  |= kb.vKey.isPressed;
            f.look  |= kb.cKey.isPressed;
            f.punch |= kb.spaceKey.isPressed;
            f.kick  |= kb.eKey.isPressed;
            if (kb.wKey.isPressed) f.vertical = 1f; else if (kb.sKey.isPressed) f.vertical = -1f;
            if (kb.digit1Key.isPressed) f.quick = 1; else if (kb.digit2Key.isPressed) f.quick = 2;
            else if (kb.digit3Key.isPressed) f.quick = 3; else if (kb.digit4Key.isPressed) f.quick = 4;
        }
        if (right)
        {
            f.throttle |= kb.upArrowKey.isPressed;
            f.brake    |= kb.downArrowKey.isPressed;
            if (kb.leftArrowKey.isPressed)  f.digitalSteer -= 1f;
            if (kb.rightArrowKey.isPressed) f.digitalSteer += 1f;
            f.drift |= kb.rightShiftKey.isPressed || kb.rightCtrlKey.isPressed;
            f.item  |= kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.slashKey.isPressed;
            f.reset |= kb.backspaceKey.isPressed;
            f.pit   |= kb.rightAltKey.isPressed || kb.periodKey.isPressed;
            f.talk  |= kb.mKey.isPressed;
            f.look  |= kb.commaKey.isPressed;
            f.punch |= kb.rightShiftKey.isPressed;
            f.kick  |= kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            if (kb.upArrowKey.isPressed) f.vertical = 1f; else if (kb.downArrowKey.isPressed) f.vertical = -1f;
            if (kb.digit7Key.isPressed || kb.numpad1Key.isPressed) f.quick = 1; else if (kb.digit8Key.isPressed || kb.numpad2Key.isPressed) f.quick = 2;
            else if (kb.digit9Key.isPressed || kb.numpad3Key.isPressed) f.quick = 3; else if (kb.digit0Key.isPressed || kb.numpad4Key.isPressed) f.quick = 4;
        }
        f.digitalSteer = Mathf.Clamp(f.digitalSteer, -1f, 1f);
        f.pause |= kb.escapeKey.isPressed || (left && right && kb.pKey.isPressed);
    }

    Gamepad litPad;

    /// PS4 / PS5 controllers: light bar shows the player's colour.
    void LightUp(Gamepad pad)
    {
        litPad = pad;
        if (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad ds)
        {
            var id = GetComponent<KartIdentity>();
            Color c = id != null && id.isHuman ? id.color : new Color(0.2f, 0.5f, 1f);
            ds.SetLightBarColor(c);
        }
    }

    static bool IsSwitchPad(Gamepad pad) => pad.GetType().Name.Contains("Switch");

    void ReadGamepad(ref Frame f, Gamepad pad)
    {
        if (pad == null) return;

        // Nintendo layout: accelerate with A (east position), brake with B (south)
        ButtonControl accelBtn = IsSwitchPad(pad) ? pad.buttonEast  : pad.buttonSouth;
        ButtonControl brakeBtn = IsSwitchPad(pad) ? pad.buttonSouth : pad.buttonEast;

        f.throttle |= accelBtn.isPressed || pad.rightTrigger.ReadValue() > 0.2f;
        f.brake    |= brakeBtn.isPressed || pad.leftTrigger.ReadValue() > 0.25f;
        f.drift    |= pad.rightShoulder.isPressed;
        f.item     |= pad.leftShoulder.isPressed || pad.buttonWest.isPressed;
        f.reset    |= pad.selectButton.isPressed;
        f.pause    |= pad.startButton.isPressed;
        f.pit      |= pad.buttonNorth.isPressed || pad.dpad.down.isPressed || pad.rightStickButton.isPressed;   // Y / Triangle / X (Switch)
        f.talk     |= pad.dpad.up.isPressed;
        f.look     |= pad.leftStickButton.isPressed;                     // L3: look behind
        f.punch    |= accelBtn.isPressed;
        f.kick     |= pad.buttonWest.isPressed;
        float vy = Mathf.Abs(pad.dpad.y.ReadValue()) > 0.5f ? pad.dpad.y.ReadValue() : pad.leftStick.ReadValue().y;
        if (Mathf.Abs(vy) > Mathf.Abs(f.vertical)) f.vertical = vy;
        // Quick radio: flick the right stick (up / right / down / left)
        Vector2 rs = pad.rightStick.ReadValue();
        if (rs.magnitude > 0.8f && f.quick == 0)
            f.quick = Mathf.Abs(rs.y) > Mathf.Abs(rs.x) ? (rs.y > 0f ? 1 : 3) : (rs.x > 0f ? 2 : 4);

        // Stick with radial deadzone + response curve
        Vector2 stick = pad.leftStick.ReadValue();
        float x = ShapeAxis(stick, stickDeadzone, stickResponseCurve);
        if (Mathf.Abs(x) > Mathf.Abs(f.analogSteer)) f.analogSteer = x;

        float dpad = pad.dpad.x.ReadValue();
        if (Mathf.Abs(dpad) > 0.5f) f.digitalSteer = Mathf.Sign(dpad);
    }

    void ReadJoystick(ref Frame f, Joystick joy)
    {
        if (joy == null) return;
        Vector2 stick = joy.stick.ReadValue();
        float x = ShapeAxis(stick, Mathf.Max(stickDeadzone, 0.18f), stickResponseCurve);
        if (Mathf.Abs(x) > Mathf.Abs(f.analogSteer)) f.analogSteer = x;
        if (joy.trigger != null) f.throttle |= joy.trigger.isPressed;
    }

    static float ShapeAxis(Vector2 stick, float deadzone, float curve)
    {
        float mag = stick.magnitude;
        if (mag < deadzone) return 0f;
        float scaled = Mathf.Clamp01((mag - deadzone) / (0.95f - deadzone));
        float x = stick.x / mag * scaled;
        return Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), curve);
    }

    static double LastKeyboardTime() => Keyboard.current != null ? Keyboard.current.lastUpdateTime : 0;

    static bool IsPlayStation(Gamepad pad) => pad != null && (pad.GetType().Name.Contains("DualShock") || pad.GetType().Name.Contains("DualSense"));

    /// Pit button name as printed on this controller.
    static string PadPitName(Gamepad pad) => IsPlayStation(pad) ? "TRIANGLE" : pad != null && IsSwitchPad(pad) ? "X" : "Y";

    static string PadHint(Gamepad pad)
    {
        string n = pad.GetType().Name;
        if (n.Contains("DualShock") || n.Contains("DualSense"))
            return "Cross/R2 drive | Circle/L2 brake | R1 drift | L1/Square item | L3 look back | TRIANGLE pit | D-pad up radio | R-stick messages | OPTIONS pause";
        if (n.Contains("Switch"))
            return "A/ZR drive | B/ZL brake | R drift | L/Y item | L-stick look back | X pit | D-pad up radio | + pause";
        return "A/RT drive | B/LT brake | RB drift | LB/X item | LS look back | Y pit | D-pad up radio | R-stick messages | MENU pause";
    }
}
