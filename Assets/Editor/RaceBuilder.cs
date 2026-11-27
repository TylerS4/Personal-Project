using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Scene wiring for the race (called by PitStopGreyboxBuilder): the RaceTuning asset, the RaceDirector, and the race
/// screens (TV circuit map, standings tower) placed just in front of the garage's TV and results panel.
/// Menu: Tools > Pit Stop > Reset Race Tuning puts the asset back to the defaults in RaceTuning.cs.
/// </summary>
public static class RaceBuilder
{
    public const string TuningPath = "Assets/Settings/RaceTuning.asset";
    const string ScreenMaterialPath = "Assets/Materials/PitStop/M_ScreenVertexColour.mat";

    /// <summary>The tuning asset: created with the code defaults if missing, otherwise kept (it may hold tuned values).</summary>
    public static RaceTuning EnsureTuning()
    {
        var tuning = AssetDatabase.LoadAssetAtPath<RaceTuning>(TuningPath);
        if (tuning == null)
        {
            tuning = ScriptableObject.CreateInstance<RaceTuning>();
            AssetDatabase.CreateAsset(tuning, TuningPath);
        }
        return tuning;
    }

    [MenuItem("Tools/Pit Stop/Reset Race Tuning")]
    public static void ResetTuning()
    {
        var tuning = EnsureTuning();
        var fresh = ScriptableObject.CreateInstance<RaceTuning>();
        EditorUtility.CopySerialized(fresh, tuning);
        tuning.name = "RaceTuning";
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(tuning);
        AssetDatabase.SaveAssets();
        Debug.Log("[Race] RaceTuning.asset reset to the defaults in RaceTuning.cs");
    }

    // Unlit vertex-colour material for the screen meshes (URP Particles/Unlit multiplies by the vertex colour).
    static Material ScreenMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ScreenMaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, ScreenMaterialPath);
        }
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Cull", 0f);                      // both sides: no winding worries
        mat.doubleSidedGI = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static RaceDirector BuildDirector(Transform systems)
    {
        var director = new GameObject("RaceDirector").AddComponent<RaceDirector>();
        director.transform.SetParent(systems, false);
        Set(director, ("tuning", EnsureTuning()));
        return director;
    }

    /// <summary>Engineer + the link between the race and the real pit box + the race pit board on the timing stand.</summary>
    public static Engineer BuildPitLink(Transform systems, RaceDirector director, PitBox box, PitStrategy strategy, PitStopTimer timer,
                                        UsedTireCart cart, WingStand wingStand, Transform pitBoardScreen)
    {
        var engineer = Group("Engineer", systems).gameObject.AddComponent<Engineer>();
        Set(engineer, ("director", director));
        Set(director, ("box", box), ("strategy", strategy), ("timer", timer), ("engineer", engineer), ("cart", cart), ("wingStand", wingStand));

        // Race pit board: two call blocks above the "LAST" line (screen 1.76 x 0.96, text faces the box = -Z).
        var board = new GameObject("PitBoardRace", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        board.transform.SetParent(pitBoardScreen, false);
        board.transform.SetPositionAndRotation(pitBoardScreen.position + Vector3.up * 0.13f, Quaternion.identity);
        board.rectTransform.sizeDelta = new Vector2(1.7f, 0.66f);
        board.fontSize = 1.9f;                          // four lines fill the 0.66 m above the LAST line
        board.overflowMode = TextOverflowModes.Overflow;
        board.fontStyle = FontStyles.Bold;
        board.alignment = TextAlignmentOptions.Center;
        board.enableWordWrapping = false;
        board.lineSpacing = -10f;
        board.text = "";
        var calls = board.gameObject.AddComponent<PitBoardCalls>();
        Set(calls, ("director", director), ("engineer", engineer), ("strategy", strategy), ("text", board));
        return engineer;
    }

    /// <summary>TV map + standings tower under SYSTEMS/RaceScreens, 12 mm in front of the two wall screens.</summary>
    public static void BuildScreens(Transform systems, RaceDirector director, PitStopTimer timer, TextMeshPro practiceTv,
                                    TextMeshPro practiceResults, Vector3 tvCentre, Vector3 resultsCentre, Quaternion rotation)
    {
        var screens = Group("RaceScreens", systems);
        var mat = ScreenMaterial();
        Vector3 toViewer = rotation * Vector3.back;

        // ---------- TV: circuit map (screen 1.6 x 0.9)
        var tv = Group("TV_Map", screens);
        tv.SetPositionAndRotation(tvCentre + toViewer * 0.012f, rotation);
        var tvRoot = Group("Race", tv);
        var trackFilter = MeshObject("Track", tvRoot, mat);
        var dotsFilter = MeshObject("Dots", tvRoot, mat);
        var lap = Text("Lap", tvRoot, new Vector2(-0.42f, 0.365f), new Vector2(0.7f, 0.14f), 1.25f, TextAlignmentOptions.Left, "LAP 1/12");
        var title = Text("Title", tvRoot, new Vector2(0.36f, 0.385f), new Vector2(0.8f, 0.08f), 0.5f, TextAlignmentOptions.Right, "CIRCUIT");
        title.color = new Color(0.56f, 0.56f, 0.58f);
        var weather = Text("Weather", tvRoot, new Vector2(0.57f, -0.12f), new Vector2(0.42f, 0.22f), 0.9f, TextAlignmentOptions.Top, "DRY");
        var info = Text("Info", tvRoot, new Vector2(0f, -0.385f), new Vector2(1.5f, 0.1f), 0.8f, TextAlignmentOptions.Center, "");
        var numbers = new TextMeshPro[2];
        for (int i = 0; i < 2; i++)
        {
            numbers[i] = Text("Number_" + (i + 1), tvRoot, Vector2.zero, new Vector2(0.08f, 0.08f), 0.5f, TextAlignmentOptions.Center, (i + 1).ToString());
            numbers[i].enableWordWrapping = false;
        }
        // "SC" on the safety car marker (dark on yellow).
        var scLabel = Text("SC_Label", tvRoot, Vector2.zero, new Vector2(0.06f, 0.045f), 0.3f, TextAlignmentOptions.Center, "SC");
        scLabel.enableWordWrapping = false;
        scLabel.color = new Color(0.1f, 0.09f, 0.03f);
        scLabel.enabled = false;
        var map = tv.gameObject.AddComponent<RaceMapScreen>();
        Set(map, ("director", director), ("timer", timer), ("raceRoot", tvRoot.gameObject), ("practiceRoot", practiceTv.gameObject),
            ("trackFilter", trackFilter), ("dotsFilter", dotsFilter), ("lapText", lap), ("titleText", title),
            ("weatherText", weather), ("infoText", info), ("scLabel", scLabel));
        SetArray(map, "numberTexts", numbers);

        // ---------- Results panel: standings tower (panel 2.3 x 1.25)
        var tower = Group("Tower", screens);
        tower.SetPositionAndRotation(resultsCentre + toViewer * 0.012f, rotation);
        var towerRoot = Group("Race", tower);
        var towerMesh = MeshObject("Bars", towerRoot, mat);
        var header = Text("Header", towerRoot, new Vector2(0f, 0.545f), new Vector2(2.2f, 0.12f), 0.85f, TextAlignmentOptions.Left, "STANDINGS");
        var footer = Text("Footer", towerRoot, new Vector2(0f, -0.535f), new Vector2(2.2f, 0.16f), 0.62f, TextAlignmentOptions.Left, "LAST STOP");
        const float rowsY = -0.01f, rowsH = 0.95f, font = 0.78f;
        var posCol  = Text("Col_Pos",  towerRoot, new Vector2(-1.02f, rowsY), new Vector2(0.18f, rowsH), font, TextAlignmentOptions.TopRight, "1");
        var nameCol = Text("Col_Name", towerRoot, new Vector2(-0.49f, rowsY), new Vector2(0.70f, rowsH), font, TextAlignmentOptions.TopLeft, "1 VEG");
        var gapCol  = Text("Col_Gap",  towerRoot, new Vector2( 0.02f, rowsY), new Vector2(0.60f, rowsH), font, TextAlignmentOptions.TopRight, "+0.0");
        var tyreCol = Text("Col_Tyre", towerRoot, new Vector2( 0.63f, rowsY), new Vector2(0.30f, rowsH), font, TextAlignmentOptions.TopLeft, "M 0");
        var tagCol  = Text("Col_Tag",  towerRoot, new Vector2( 0.95f, rowsY), new Vector2(0.32f, rowsH), font, TextAlignmentOptions.TopLeft, "PIT");
        foreach (var col in new[] { posCol, nameCol, gapCol, tyreCol, tagCol }) col.enableWordWrapping = false;
        var standings = tower.gameObject.AddComponent<StandingsTower>();
        Set(standings, ("director", director), ("timer", timer), ("raceRoot", towerRoot.gameObject),
            ("practiceRoot", practiceResults.gameObject), ("meshFilter", towerMesh), ("headerText", header), ("footerText", footer),
            ("posColumn", posCol), ("nameColumn", nameCol), ("gapColumn", gapCol), ("tyreColumn", tyreCol), ("tagColumn", tagCol));

        // ---------- Stop card (1.4 x 0.5) under the TV, same angle: where the time went in the last stop, 8 s after
        // each release. Its own backing is drawn in the mesh, so the wall shows when it's hidden. Above the nose rack
        // (top 1.45 m): y 1.51..2.01, TV bottom 2.05.
        var card = Group("StopCard", screens);
        card.SetPositionAndRotation(tvCentre + Vector3.up * -0.74f + toViewer * 0.03f, rotation);
        var cardRoot = Group("Card", card);
        var cardMesh = MeshObject("Bars", cardRoot, mat);
        var cardTitle = Text("Title", cardRoot, new Vector2(0f, 0.175f), new Vector2(1.34f, 0.11f), 0.62f, TextAlignmentOptions.Left, "STOP");
        cardTitle.enableWordWrapping = false;
        cardTitle.enableAutoSizing = true;              // long titles (penalty + best) shrink instead of running off the card
        cardTitle.fontSizeMin = 0.4f;
        cardTitle.fontSizeMax = 0.62f;
        var cardLabels = Text("Labels", cardRoot, new Vector2(0f, -0.135f), new Vector2(1.34f, 0.2f), 0.42f, TextAlignmentOptions.Top, "");
        cardLabels.enableAutoSizing = true;
        cardLabels.fontSizeMin = 0.3f;
        cardLabels.fontSizeMax = 0.42f;
        var stopCard = card.gameObject.AddComponent<StopCard>();
        Set(stopCard, ("timer", timer), ("root", cardRoot.gameObject), ("meshFilter", cardMesh),
            ("titleText", cardTitle), ("labelsText", cardLabels));
    }

    // ---------------------------------------------------------------- helpers

    public static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static MeshFilter MeshObject(string name, Transform parent, Material mat)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return go.GetComponent<MeshFilter>();
    }

    // TextMeshPro on a screen: local XY position, 4 mm toward the viewer of the screen meshes.
    public static TextMeshPro Text(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize,
                                   TextAlignmentOptions align, string text)
    {
        var tmp = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        tmp.transform.SetParent(parent, false);
        tmp.transform.localPosition = new Vector3(pos.x, pos.y, -0.004f);
        tmp.rectTransform.sizeDelta = size;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.text = text;
        return tmp;
    }

    public static void Set(Component c, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(c);
        foreach (var (field, value) in refs)
        {
            var prop = so.FindProperty(field);
            if (prop == null) throw new System.Exception($"[RaceBuilder] {c.GetType().Name} has no field '{field}'");
            prop.objectReferenceValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetArray(Component c, string field, params Object[] values)
    {
        var so = new SerializedObject(c);
        var prop = so.FindProperty(field);
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
