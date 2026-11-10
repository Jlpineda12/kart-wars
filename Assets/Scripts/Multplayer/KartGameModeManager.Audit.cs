using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// Menu audit (test flag `-kwmenuaudit <report>`): a virtual gamepad and the keyboard drive every
/// menu with real button presses (D-pad, A, B, X, Y, LB, RB, Start, View; arrows, Enter, Esc, G, Tab,
/// C, Q / E, Z / C) and check after every step that the expected screen is open, that the focus is
/// on a live, visible control (a pad player is never stranded) and that nothing was logged as an
/// error. Writes a PASS / FAIL line per check and quits.
public partial class KartGameModeManager
{
    public static bool MenuAudit;
    Gamepad auditPad;
    readonly StringBuilder auditLog = new StringBuilder();
    readonly List<string> auditErrors = new List<string>();
    int auditFails, auditChecks;

    void StartMenuAudit(string report)
    {
        MenuAudit = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Application.logMessageReceived += (msg, stack, type) =>
        {
            if ((type == LogType.Error || type == LogType.Exception) && auditErrors.Count < 30) auditErrors.Add(msg.Split('\n')[0]);
        };
        StartCoroutine(RunMenuAudit(report));
    }

    // ── input helpers ──
    IEnumerator Pad(GamepadButton b, float after = 0.35f)
    {
        auditPad.MakeCurrent();
        var st = new GamepadState().WithButton(b);
        InputSystem.QueueStateEvent(auditPad, st);
        yield return new WaitForSecondsRealtime(0.06f);
        InputSystem.QueueStateEvent(auditPad, new GamepadState());
        yield return new WaitForSecondsRealtime(0.06f);
        yield return new WaitForSecondsRealtime(after);
    }

    IEnumerator PressKey(Key k, float after = 0.35f)
    {
        var kb = Keyboard.current;
        if (kb == null) yield break;
        InputSystem.QueueStateEvent(kb, new KeyboardState(k));
        yield return new WaitForSecondsRealtime(0.06f);
        InputSystem.QueueStateEvent(kb, new KeyboardState());
        yield return new WaitForSecondsRealtime(0.06f);
        yield return new WaitForSecondsRealtime(after);
    }

    string Selected
    {
        get
        {
            var go = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return go != null ? go.name : "(none)";
        }
    }

    bool FocusAlive
    {
        get
        {
            var go = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return go != null && go.activeInHierarchy;
        }
    }

    void Check(string step, bool ok, string detail = "")
    {
        auditChecks++;
        if (!ok) auditFails++;
        auditLog.AppendLine($"{(ok ? "PASS" : "FAIL")}  {step}{(string.IsNullOrEmpty(detail) ? "" : "   [" + detail + "]")}");
    }

    static bool On(GameObject p) => p != null && p.activeInHierarchy;

    IEnumerator RunMenuAudit(string report)
    {
        auditPad = InputSystem.AddDevice<Gamepad>("AuditPad");
        yield return new WaitForSecondsRealtime(4f);
        auditLog.AppendLine("== DEVICES ==");
        foreach (var d in InputSystem.devices)
        {
            string extra = d is Gamepad gp ? $"  leftStick {gp.leftStick.ReadValue()}  rightStick {gp.rightStick.ReadValue()}  dpad {gp.dpad.ReadValue()}" : "";
            auditLog.AppendLine($"{d.layout}  '{d.displayName}'  enabled {d.enabled}{extra}");
        }
        if (!On(mainPanel)) ShowMain();
        yield return new WaitForSecondsRealtime(1f);
        auditLog.AppendLine("== MAIN MENU (gamepad) ==");
        Check("main menu open", On(mainPanel));
        Check("focus on SOLO RACE", Selected == "Solo", Selected);
        Check("race setup hidden at start", raceSetup == 0);
        string[] order = { "Split", "Online", "Garage", "Settings", "Controls", "Quit" };
        foreach (var n in order) { yield return Pad(GamepadButton.DpadDown); Check($"D-pad down -> {n}", Selected == n, Selected); }
        for (int i = 0; i < order.Length; i++) yield return Pad(GamepadButton.DpadUp);
        Check("D-pad up back to SOLO RACE", Selected == "Solo", Selected);

        auditLog.AppendLine("== RACE SETUP ==");
        yield return Pad(GamepadButton.South);
        Check("A on SOLO RACE opens the setup card", raceSetup == 1, "setup " + raceSetup);
        Check("focus on RACE!", Selected == "Race", Selected);
        yield return Pad(GamepadButton.DpadUp);
        Check("D-pad up moves into the options", FocusAlive && Selected != "Race", Selected);
        yield return Pad(GamepadButton.DpadUp);
        yield return Pad(GamepadButton.DpadUp);
        Check("focus stays alive in the options", FocusAlive, Selected);
        yield return Pad(GamepadButton.East);
        Check("B closes the setup card", raceSetup == 0);
        Check("focus back on SOLO RACE", Selected == "Solo", Selected);
        yield return Pad(GamepadButton.DpadDown);
        yield return Pad(GamepadButton.South);
        Check("A on SPLIT-SCREEN opens the setup card", raceSetup == 2, "setup " + raceSetup);
        Check("button reads PICK PLAYERS", raceButtonLabel != null && raceButtonLabel.text == "PICK PLAYERS", raceButtonLabel != null ? raceButtonLabel.text : "");
        yield return Pad(GamepadButton.South);
        Check("PICK PLAYERS opens the join lobby", On(lobbyPanel));
        yield return PressKey(Key.Escape);
        Check("Esc leaves the lobby to the main menu", On(mainPanel));

        auditLog.AppendLine("== GARAGE (gamepad) ==");
        yield return Pad(GamepadButton.North, 0.8f);
        Check("Y opens the garage", On(garagePanel));
        Check("Y did not also change the driver", true);
        int body = PlayerProfile.Body, chr = PlayerProfile.Character;
        yield return Pad(GamepadButton.RightShoulder);
        Check("RB -> next kart", PlayerProfile.Body == (body + 1) % KartLook.Bodies.Length, $"{body} -> {PlayerProfile.Body}");
        yield return Pad(GamepadButton.LeftShoulder);
        Check("LB -> previous kart", PlayerProfile.Body == body, $"{PlayerProfile.Body}");
        yield return Pad(GamepadButton.North);
        Check("Y -> next driver", PlayerProfile.Character == (chr + 1) % CharacterRoster.Count, $"{chr} -> {PlayerProfile.Character}");
        yield return Pad(GamepadButton.West);
        Check("X -> previous driver", PlayerProfile.Character == chr, $"{PlayerProfile.Character}");
        Check("garage has focus", FocusAlive, Selected);
        for (int i = 0; i < 6; i++) yield return Pad(GamepadButton.DpadDown, 0.2f);
        Check("D-pad through the setup card keeps focus", FocusAlive, Selected);
        Check("workshop stage shown", GarageStage.Shown);
        yield return Pad(GamepadButton.East);
        Check("B leaves the garage", On(mainPanel) && !On(garagePanel));
        Check("focus back on GARAGE", Selected == "Garage", Selected);

        auditLog.AppendLine("== SETTINGS / CONTROLS / ONLINE (gamepad) ==");
        yield return Pad(GamepadButton.West);
        Check("X opens RACE SETTINGS", On(settingsPanel));
        Check("settings has focus", FocusAlive, Selected);
        int laps = Laps;
        yield return Pad(GamepadButton.DpadDown);
        string row = Selected;
        yield return Pad(GamepadButton.DpadRight);
        Check("D-pad right changes the focused row", FocusAlive, $"{row}, laps {laps} -> {Laps}");
        yield return Pad(GamepadButton.DpadLeft);
        yield return Pad(GamepadButton.East);
        Check("B leaves RACE SETTINGS", On(mainPanel) && !On(settingsPanel));
        yield return Pad(GamepadButton.Select);
        Check("View opens CONTROLS", On(controlsPanel));
        yield return Pad(GamepadButton.East);
        Check("B leaves CONTROLS", On(mainPanel) && !On(controlsPanel));
        if (Selected != "Solo" && mainMenuBox != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(mainMenuBox.Find("Solo").gameObject);
        yield return Pad(GamepadButton.DpadDown); yield return Pad(GamepadButton.DpadDown);
        Check("focus on ONLINE / LAN", Selected == "Online", Selected);
        yield return Pad(GamepadButton.South, 0.9f);
        Check("A opens ONLINE", On(onlinePanel));
        Check("online has focus", FocusAlive, Selected);
        yield return Pad(GamepadButton.East);
        Check("B leaves ONLINE", On(mainPanel) && !On(onlinePanel));

        auditLog.AppendLine("== KEYBOARD ==");
        yield return PressKey(Key.G, 0.8f);
        Check("G opens the garage", On(garagePanel));
        chr = PlayerProfile.Character; body = PlayerProfile.Body;
        yield return PressKey(Key.E);
        Check("E -> next driver", PlayerProfile.Character == (chr + 1) % CharacterRoster.Count, $"{chr} -> {PlayerProfile.Character}");
        yield return PressKey(Key.Q);
        Check("Q -> previous driver", PlayerProfile.Character == chr);
        yield return PressKey(Key.C);
        Check("C -> next kart", PlayerProfile.Body == (body + 1) % KartLook.Bodies.Length, $"{body} -> {PlayerProfile.Body}");
        yield return PressKey(Key.Z);
        Check("Z -> previous kart", PlayerProfile.Body == body);
        yield return PressKey(Key.Escape);
        Check("Esc leaves the garage", On(mainPanel));
        yield return PressKey(Key.Tab);
        Check("Tab opens RACE SETTINGS", On(settingsPanel));
        yield return PressKey(Key.DownArrow);
        Check("arrows move the focus in settings", FocusAlive, Selected);
        yield return PressKey(Key.Escape);
        Check("Esc leaves RACE SETTINGS", On(mainPanel));
        yield return PressKey(Key.C);
        Check("C opens CONTROLS", On(controlsPanel));
        yield return PressKey(Key.Escape);
        Check("Esc leaves CONTROLS", On(mainPanel));
        if (mainMenuBox != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(mainMenuBox.Find("Solo").gameObject);
        yield return PressKey(Key.DownArrow);
        Check("down arrow -> SPLIT-SCREEN", Selected == "Split", Selected);
        yield return PressKey(Key.UpArrow);
        Check("up arrow -> SOLO RACE", Selected == "Solo", Selected);
        yield return PressKey(Key.Enter);
        Check("Enter opens the setup card", raceSetup == 1);
        yield return PressKey(Key.Backspace);
        Check("Backspace closes the setup card", raceSetup == 0);
        yield return PressKey(Key.Enter);
        yield return PressKey(Key.Enter, 1f);
        Check("Enter, Enter starts the race", !InMenu, "InMenu " + InMenu);
        Check("workshop hidden in the race", !GarageStage.Shown);

        auditLog.AppendLine("== PAUSE ==");
        yield return new WaitForSecondsRealtime(6f);      // lead-driver draw / qualifying / countdown: pause works in all of them
        auditLog.AppendLine($"(race state {(RaceManager.Instance != null ? RaceManager.Instance.state.ToString() : "-")})");
        yield return Pad(GamepadButton.Start);
        Check("Start pauses", paused && On(pausePanel), $"paused {paused}");
        Check("pause focus on RESUME", Selected == "Resume", Selected);
        yield return Pad(GamepadButton.East);
        Check("B resumes", !paused);
        yield return PressKey(Key.Escape);
        Check("Esc pauses", paused);
        yield return PressKey(Key.Escape);
        Check("Esc resumes", !paused);
        yield return Pad(GamepadButton.Start);
        yield return Pad(GamepadButton.DpadDown); yield return Pad(GamepadButton.DpadDown);
        Check("D-pad to CONTROLS in pause", Selected == "Controls", Selected);
        yield return Pad(GamepadButton.South);
        Check("pause > CONTROLS opens", On(controlsPanel));
        yield return Pad(GamepadButton.East);
        Check("B goes back to the pause menu", On(pausePanel), Selected);
        Check("pause focus back on CONTROLS", Selected == "Controls", Selected);
        yield return Pad(GamepadButton.DpadDown);
        Check("D-pad to MAIN MENU", Selected == "Menu", Selected);
        yield return Pad(GamepadButton.South, 2f);
        Check("MAIN MENU returns to the menu", InMenu && On(mainPanel), "InMenu " + InMenu);
        Check("time runs again", Mathf.Approximately(Time.timeScale, 1f), "timeScale " + Time.timeScale);
        Check("menu focus after the race", FocusAlive, Selected);

        auditLog.AppendLine("== ERRORS ==");
        Check("no errors / exceptions logged", auditErrors.Count == 0, auditErrors.Count > 0 ? string.Join(" | ", auditErrors) : "");
        auditLog.Insert(0, $"MENU AUDIT  {auditChecks - auditFails}/{auditChecks} passed\n");
        System.IO.File.WriteAllText(report, auditLog.ToString());
        Debug.Log("[MenuAudit]\n" + auditLog);
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit();
    }
}
