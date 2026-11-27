using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Builds the game flow UI for PitStopGreyboxBuilder (after the Options menu, whose uGUI helpers and look it reuses):
/// the start panel and the end panel floating in front of the player start (world-space canvases, ray + poke), a
/// small corner panel above the garage cabinets (BACK TO MENU / ABANDON RACE), and the GameFlow component.
/// </summary>
public static class FlowBuilder
{
    static readonly Color Panel = new Color(0.06f, 0.07f, 0.09f, 1f);
    static readonly Color Blue = new Color(0.05f, 0.25f, 0.8f);
    static readonly Color Muted = new Color(0.7f, 0.74f, 0.8f);

    // In front of the XR Origin start (1.8, 0, -3.8), a little to the right so the wheel gun on its hook stays clear.
    static readonly Vector3 PanelPosition = new Vector3(2.2f, 1.5f, -2.5f);
    static readonly Vector3 PlayerStart = new Vector3(1.8f, 1.5f, -3.8f);

    public static GameFlow Build(Transform systems, Camera head, RaceDirector director, PitBox box, PitStopTimer timer,
                                 TireRackFiller rack, UsedTireCart cart, WingStand wingStand,
                                 RearWingStand rearStand = null, Transform boardScreen = null)
    {
        var root = RaceBuilder.Group("GameFlow", systems);
        var facing = Quaternion.LookRotation((PanelPosition - PlayerStart).normalized);   // canvas front faces the player

        // ---------- Start panel (1.0 x 0.76 m): title, race buttons, difficulty stepper, saved best, hint
        var start = Canvas(root, "StartPanel", head, new Vector2(1000, 760), PanelPosition, facing);
        OptionsMenuBuilder.Image(start, "Background", Vector2.zero, new Vector2(1000, 760), Panel);
        OptionsMenuBuilder.Image(start, "TitleBar", new Vector2(0, 315), new Vector2(1000, 130), new Color(0.03f, 0.04f, 0.05f, 1f));
        OptionsMenuBuilder.Image(start, "TitleStripe", new Vector2(0, 248), new Vector2(1000, 4), Blue);
        OptionsMenuBuilder.Text(start, "Title", new Vector2(0, 332), new Vector2(940, 70), "PIT STOP VR", 60, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        OptionsMenuBuilder.Text(start, "Subtitle", new Vector2(0, 278), new Vector2(940, 40), "KESTREL GP  -  HARROWGATE RING  -  CARS 1 AND 2",
                                24, TextAlignmentOptions.Center).color = Muted;
        var shortB = OptionsMenuBuilder.Button(start, "StartShort", new Vector2(-240, 165), new Vector2(450, 110), "START RACE\n<size=60%>SHORT  -  8 LAPS, ABOUT 5 MIN</size>", 34);
        var normalB = OptionsMenuBuilder.Button(start, "StartNormal", new Vector2(240, 165), new Vector2(450, 110), "START RACE\n<size=60%>NORMAL  -  12 LAPS, ABOUT 8 MIN</size>", 34);
        var practiceB = OptionsMenuBuilder.Button(start, "Practice", new Vector2(-240, 25), new Vector2(450, 100), "PRACTICE\n<size=60%>FREE PIT STOPS, NO RACE</size>", 34);
        var optionsB = OptionsMenuBuilder.Button(start, "Options", new Vector2(240, 25), new Vector2(450, 100), "OPTIONS", 34);
        // Difficulty: < LEVEL > stepper (GameSettings.Difficulty) with the level's one-line description under it.
        var diffDown = OptionsMenuBuilder.Button(start, "DifficultyDown", new Vector2(-400, -80), new Vector2(110, 70), "<", 40);
        var diffUp = OptionsMenuBuilder.Button(start, "DifficultyUp", new Vector2(400, -80), new Vector2(110, 70), ">", 40);
        var diffText = OptionsMenuBuilder.Text(start, "Difficulty", new Vector2(0, -80), new Vector2(640, 60), "DIFFICULTY   NORMAL", 32, TextAlignmentOptions.Center);
        var diffInfo = OptionsMenuBuilder.Text(start, "DifficultyInfo", new Vector2(0, -132), new Vector2(940, 36), "", 22, TextAlignmentOptions.Center);
        diffInfo.color = Muted;
        OptionsMenuBuilder.Image(start, "BestStripe", new Vector2(0, -205), new Vector2(940, 70), new Color(1, 1, 1, 0.04f));
        var best = OptionsMenuBuilder.Text(start, "Best", new Vector2(0, -205), new Vector2(920, 60), "NO RESULT YET", 28, TextAlignmentOptions.Center);
        OptionsMenuBuilder.Text(start, "Hint", new Vector2(0, -305), new Vector2(940, 90),
            "The engineer calls each stop on the radio and the pit board about a lap ahead.\nFetch the tyres from the wall to the rack before the car arrives.",
            22, TextAlignmentOptions.Center).color = Muted;

        // ---------- End panel (1.3 x 0.8 m), same place
        var end = Canvas(root, "EndPanel", head, new Vector2(1300, 800), PanelPosition + Vector3.up * 0.05f, facing);
        OptionsMenuBuilder.Image(end, "Background", Vector2.zero, new Vector2(1300, 800), Panel);
        OptionsMenuBuilder.Image(end, "TitleBar", new Vector2(0, 350), new Vector2(1300, 100), new Color(0.03f, 0.04f, 0.05f, 1f));
        OptionsMenuBuilder.Image(end, "TitleStripe", new Vector2(0, 298), new Vector2(1300, 4), Blue);
        var endTitle = OptionsMenuBuilder.Text(end, "Title", new Vector2(-130, 350), new Vector2(980, 80), "CHEQUERED FLAG", 48, TextAlignmentOptions.MidlineLeft);   // right end: PIT STOPS button
        endTitle.fontStyle = FontStyles.Bold;
        endTitle.enableWordWrapping = false;
        endTitle.enableAutoSizing = true;               // circuit + laps + difficulty fit next to the button
        endTitle.fontSizeMin = 30;
        endTitle.fontSizeMax = 48;
        var endLeft = OptionsMenuBuilder.Text(end, "Left", new Vector2(-315, 120), new Vector2(600, 320), "", 30, TextAlignmentOptions.TopLeft);
        var endRight = OptionsMenuBuilder.Text(end, "Right", new Vector2(325, 120), new Vector2(600, 320), "", 30, TextAlignmentOptions.TopLeft);
        endLeft.lineSpacing = endRight.lineSpacing = 22f;
        OptionsMenuBuilder.Image(end, "SummaryStripe", new Vector2(0, -150), new Vector2(1240, 150), new Color(1, 1, 1, 0.04f));
        var summary = OptionsMenuBuilder.Text(end, "Summary", new Vector2(0, -150), new Vector2(1200, 140), "", 34, TextAlignmentOptions.Center);
        summary.lineSpacing = 25f;
        var againB = OptionsMenuBuilder.Button(end, "PlayAgain", new Vector2(-250, -315), new Vector2(460, 100), "PLAY AGAIN", 34);
        var menuB = OptionsMenuBuilder.Button(end, "Menu", new Vector2(250, -315), new Vector2(460, 100), "MENU", 34);
        // PIT STOPS page (prompt 7): toggled by the title-bar button, replaces the classification + summary.
        var stopsB = OptionsMenuBuilder.Button(end, "PitStopsButton", new Vector2(500, 350), new Vector2(260, 70), "PIT STOPS", 28);
        var stopsPage = OptionsMenuBuilder.Text(end, "PitStopsPage", new Vector2(0, 30), new Vector2(1240, 500), "", 26, TextAlignmentOptions.TopLeft);
        stopsPage.enableWordWrapping = true;
        stopsPage.lineSpacing = 12f;
        stopsPage.gameObject.SetActive(false);

        // ---------- Corner panel above the cabinets on the garage's -X wall, facing into the garage (+X)
        var corner = Canvas(root, "CornerPanel", head, new Vector2(560, 150), new Vector3(-5.2f, 1.55f, -6.1f), Quaternion.LookRotation(Vector3.left));
        OptionsMenuBuilder.Image(corner, "Background", Vector2.zero, new Vector2(560, 150), Panel);
        var cornerB = OptionsMenuBuilder.Button(corner, "Button", Vector2.zero, new Vector2(520, 110), "BACK TO MENU", 34);

        // ---------- Race setup panel on the briefing board's screen (1.9 x 1.1 m, facing +Z = the garage opening)
        RectTransform setup = null;
        TextMeshProUGUI setupForecast = null, setupStatus = null, setupTyres = null;
        Button goB = null, skipB = null;
        if (boardScreen != null)
        {
            setup = Canvas(root, "SetupPanel", head, new Vector2(1880, 1080), boardScreen.position + Vector3.forward * 0.012f,
                           Quaternion.LookRotation(Vector3.back));
            OptionsMenuBuilder.Image(setup, "Background", Vector2.zero, new Vector2(1880, 1080), Panel);
            OptionsMenuBuilder.Image(setup, "TitleBar", new Vector2(0, 470), new Vector2(1880, 140), new Color(0.03f, 0.04f, 0.05f, 1f));
            OptionsMenuBuilder.Image(setup, "TitleStripe", new Vector2(0, 398), new Vector2(1880, 5), Blue);
            OptionsMenuBuilder.Text(setup, "Title", new Vector2(0, 470), new Vector2(1800, 110), "RACE SETUP  <color=#8E8E93>REAR WING</color>",
                                    70, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;
            OptionsMenuBuilder.Text(setup, "ForecastLabel", new Vector2(0, 345), new Vector2(1800, 60), "<color=#5AA0FF>FORECAST</color>",
                                    40, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;
            setupForecast = OptionsMenuBuilder.Text(setup, "Forecast", new Vector2(0, 250), new Vector2(1800, 130), "DRY.", 54,
                                                    TextAlignmentOptions.TopLeft);
            setupForecast.enableAutoSizing = true;          // a long wet-start forecast shrinks a little
            setupForecast.fontSizeMin = 44;
            setupForecast.enableWordWrapping = true;
            setupForecast.fontSizeMax = 54;
            // Tyre allocation (prompt 11): starting tyres + sets, right side of the title bar.
            setupTyres = OptionsMenuBuilder.Text(setup, "Tyres", new Vector2(430, 470), new Vector2(940, 110), "", 36,
                                                 TextAlignmentOptions.MidlineRight);
            OptionsMenuBuilder.Text(setup, "High", new Vector2(-460, 20), new Vector2(880, 300),
                "<color=#5AA0FF><b>HIGH DOWNFORCE</b></color>\nSlower on the straights.\nKinder on the tyres.\nThe better wing when the track is wet.",
                46, TextAlignmentOptions.TopLeft).lineSpacing = 10f;
            OptionsMenuBuilder.Text(setup, "Low", new Vector2(460, 20), new Vector2(880, 300),
                "<color=#FF8A1A><b>LOW DOWNFORCE</b></color>\nAbout a second a lap faster in the dry.\nWears the tyres a little faster.\nMuch slower on a damp or wet track.",
                46, TextAlignmentOptions.TopLeft).lineSpacing = 10f;
            setupStatus = OptionsMenuBuilder.Text(setup, "Status", new Vector2(0, -205), new Vector2(1800, 80), "FIT A REAR WING ON CAR 1", 52,
                                                  TextAlignmentOptions.Center);
            setupStatus.fontStyle = FontStyles.Bold;
            OptionsMenuBuilder.Text(setup, "Hint", new Vector2(0, -265), new Vector2(1800, 50),
                "<color=#8E8E93>Take a wing from the stand and fit it to the back of car 1. Both cars race with it.</color>",
                36, TextAlignmentOptions.Center);
            skipB = OptionsMenuBuilder.Button(setup, "UseHigh", new Vector2(-420, -415), new Vector2(700, 130), "USE HIGH + GO", 46);
            goB = OptionsMenuBuilder.Button(setup, "GoToGrid", new Vector2(420, -415), new Vector2(700, 130), "GO TO GRID", 46);
        }

        var flow = root.gameObject.AddComponent<GameFlow>();
        RaceBuilder.Set(flow, ("director", director), ("box", box), ("timer", timer), ("rack", rack), ("cart", cart), ("wingStand", wingStand),
            ("map", systems.Find("RaceScreens/TV_Map").GetComponent<RaceMapScreen>()),
            ("options", systems.Find("OptionsMenu").GetComponent<OptionsMenu>()),
            ("crowd", systems.Find("PitAudio/Ambience_Crowd").GetComponent<AudioSource>()),
            ("clickSource", systems.Find("OptionsMenu/MenuClick").GetComponent<AudioSource>()),
            ("startPanel", start.gameObject), ("endPanel", end.gameObject), ("cornerPanel", corner.gameObject),
            ("shortButton", shortB), ("normalButton", normalB), ("practiceButton", practiceB), ("optionsButton", optionsB),
            ("againButton", againB), ("menuButton", menuB), ("cornerButton", cornerB),
            ("difficultyDownButton", diffDown), ("difficultyUpButton", diffUp), ("difficultyText", diffText), ("difficultyInfo", diffInfo),
            ("bestText", best), ("endTitle", endTitle), ("endLeft", endLeft), ("endRight", endRight), ("endSummary", summary),
            ("pitStopsButton", stopsB), ("pitStopsPage", stopsPage),
            ("rearStand", rearStand), ("setupPanel", setup != null ? setup.gameObject : null),
            ("setupForecast", setupForecast), ("setupStatus", setupStatus), ("setupTyres", setupTyres), ("goButton", goB), ("skipButton", skipB),
            ("cornerLabel", cornerB.GetComponentInChildren<TextMeshProUGUI>()));
        end.gameObject.SetActive(false);
        if (setup != null) setup.gameObject.SetActive(false);
        corner.gameObject.SetActive(false);
        return flow;
    }

    // World-space canvas, 1 unit = 1 mm, ray + poke through the XR UI Input Module (EventSystem made by the Options menu).
    static RectTransform Canvas(Transform parent, string name, Camera head, Vector2 size, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        var t = (RectTransform)go.transform;
        t.SetParent(parent, false);
        t.sizeDelta = size;
        t.localScale = Vector3.one * 0.001f;
        t.SetPositionAndRotation(position, rotation);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = head;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        return t;
    }
}
