using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Builds the Options menu for PitStopGreyboxBuilder: an EventSystem with the XR UI Input Module, and under
/// --- SYSTEMS ---/OptionsMenu a MenuRoot (inactive) holding a world-space canvas 0.9 x 0.6 m (900 x 600 units at
/// 1 mm) plus a dim backdrop quad behind it. Canvas: title + CLOSE, a tab bar and one page per tab with a row per
/// OptionsLayout entry (label + slider / &lt;value&gt; stepper / ON-OFF toggle / button). OptionsMenu binds the rows.
/// Dark panel + team-blue accents like the garage screens; controls are 56 units (5.6 cm) tall for ray and poke.
/// </summary>
public static class OptionsMenuBuilder
{
    static readonly Color Panel = new Color(0.06f, 0.07f, 0.09f, 1f);
    static readonly Color Control = new Color(0.17f, 0.19f, 0.24f);
    static readonly Color Blue = new Color(0.05f, 0.25f, 0.8f);
    static readonly Color Hover = new Color(0.22f, 0.36f, 0.72f);
    static readonly Color Muted = new Color(0.7f, 0.74f, 0.8f);
    static Sprite uiSprite, knob;

    public static OptionsMenu Build(Transform systems, Camera head, RigSettings rig, AudioSource clickSource)
    {
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        // Event system: XR UI Input Module drives the starter rig's near-far (ray) and poke interactors (and the mouse).
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
        es.transform.SetParent(systems, false);

        var menuGo = new GameObject("OptionsMenu");
        menuGo.transform.SetParent(systems, false);
        var root = new GameObject("MenuRoot").transform;
        root.SetParent(menuGo.transform, false);

        // Backdrop: dark see-through quad 0.35 m behind the panel (the panel faces the player, so behind = +Z).
        var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
        backdrop.name = "Backdrop";
        Object.DestroyImmediate(backdrop.GetComponent<Collider>());
        backdrop.transform.SetParent(root, false);
        backdrop.transform.localPosition = new Vector3(0, 0, 0.35f);
        backdrop.transform.localScale = new Vector3(3.6f, 2.4f, 1f);
        var br = backdrop.GetComponent<MeshRenderer>();
        br.sharedMaterial = BackdropMaterial();
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        br.receiveShadows = false;

        // Canvas (world space, 1 unit = 1 mm).
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        var canvasT = (RectTransform)canvasGo.transform;
        canvasT.SetParent(root, false);
        canvasT.sizeDelta = new Vector2(900, 600);
        canvasT.localScale = Vector3.one * 0.001f;
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = head;
        canvasGo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;   // crisp text at 1 mm per unit

        Image(canvasT, "Background", Vector2.zero, new Vector2(900, 600), Panel);
        Image(canvasT, "TitleBar", new Vector2(0, 265), new Vector2(900, 70), new Color(0.03f, 0.04f, 0.05f, 1f));
        Image(canvasT, "TitleStripe", new Vector2(0, 229), new Vector2(900, 4), Blue);
        Text(canvasT, "Title", new Vector2(-150, 265), new Vector2(560, 60), "OPTIONS  <size=60%><color=#B3BDCC>GAME PAUSED</color></size>",
             36, TextAlignmentOptions.MidlineLeft);
        Button(canvasT, "Close", new Vector2(370, 265), new Vector2(130, 52), "CLOSE", 26);

        // Tab bar
        var bar = Rect(canvasT, "TabBar", new Vector2(0, 190), new Vector2(900, 60));
        for (int i = 0; i < OptionsLayout.Tabs.Length; i++)
        {
            // Tabs: the image colour is the state (OptionsMenu sets blue / dark), so the button tint stays white.
            var tab = Button(bar, OptionsLayout.Tabs[i], new Vector2(-352 + 176 * i, 0), new Vector2(168, 56), OptionsLayout.Tabs[i], 24);
            tab.colors = Colors(Color.white);
            tab.image.color = Control;
        }

        // Pages: one row every 72 units from y 115 down.
        var pages = Rect(canvasT, "Tabs", Vector2.zero, new Vector2(900, 600));
        foreach (var tab in OptionsLayout.Tabs)
        {
            var page = Rect(pages, tab, Vector2.zero, new Vector2(900, 600));
            int i = 0;
            foreach (var row in OptionsLayout.Rows)
                if (row.tab == tab) BuildRow(page, row, 115 - 72 * i++);
        }

        var menu = menuGo.AddComponent<OptionsMenu>();
        var so = new SerializedObject(menu);
        so.FindProperty("root").objectReferenceValue = root.gameObject;
        so.FindProperty("head").objectReferenceValue = head.transform;
        so.FindProperty("rig").objectReferenceValue = rig;
        so.FindProperty("clickSource").objectReferenceValue = clickSource;
        so.ApplyModifiedPropertiesWithoutUndo();
        clickSource.transform.SetParent(menuGo.transform, false);
        return menu;
    }

    static void BuildRow(RectTransform page, OptionsLayout.Row row, float y)
    {
        var r = Rect(page, "Row_" + row.key, new Vector2(0, y), new Vector2(880, 64));
        Image(r, "Stripe", Vector2.zero, new Vector2(880, 64), new Color(1, 1, 1, 0.03f));
        Text(r, "Label", new Vector2(-255, 0), new Vector2(340, 56), row.label, 28, TextAlignmentOptions.MidlineLeft);
        switch (row.kind)
        {
            case OptionsLayout.Kind.Slider:
                Slider(r, new Vector2(110, 0), new Vector2(330, 56));
                Text(r, "Value", new Vector2(355, 0), new Vector2(120, 56), "", 26, TextAlignmentOptions.MidlineRight).color = Muted;
                break;
            case OptionsLayout.Kind.Choice:
                Button(r, "Prev", new Vector2(-30, 0), new Vector2(70, 56), "<", 32);
                Text(r, "Value", new Vector2(135, 0), new Vector2(240, 56), "", 28, TextAlignmentOptions.Center);
                Button(r, "Next", new Vector2(300, 0), new Vector2(70, 56), ">", 32);
                break;
            case OptionsLayout.Kind.Toggle:
                Toggle(r, new Vector2(30, 0), new Vector2(190, 56));
                break;
            case OptionsLayout.Kind.Button:
                Button(r, "Button", new Vector2(135, 0), new Vector2(400, 56),
                       row.key == "Reset" ? "RESET TO DEFAULTS" : row.label.ToUpperInvariant(), 24);
                break;
        }
    }

    // ---------------------------------------------------------------- uGUI helpers

    public static RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var t = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        t.SetParent(parent, false);
        t.anchoredPosition = pos;
        t.sizeDelta = size;
        return t;
    }

    public static Image Image(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var img = Rect(parent, name, pos, size).gameObject.AddComponent<Image>();
        img.sprite = uiSprite;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, Vector2 pos, Vector2 size, string text, float fontSize,
                                TextAlignmentOptions align)
    {
        var tmp = Rect(parent, name, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return tmp;
    }

    static ColorBlock Colors(Color normal) => new ColorBlock
    {
        normalColor = normal, highlightedColor = Hover, pressedColor = Blue, selectedColor = normal,
        disabledColor = new Color(0.3f, 0.3f, 0.3f), colorMultiplier = 1f, fadeDuration = 0.08f
    };

    public static Button Button(Transform parent, string name, Vector2 pos, Vector2 size, string label, float fontSize)
    {
        var img = Image(parent, name, pos, size, Color.white);
        img.raycastTarget = true;
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.colors = Colors(Control);
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Text(img.transform, "Label", Vector2.zero, size, label, fontSize, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        return button;
    }

    static void Slider(Transform parent, Vector2 pos, Vector2 size)
    {
        var area = Rect(parent, "Slider", pos, size);
        var bg = Image(area, "Background", Vector2.zero, new Vector2(size.x, 14), Control);
        bg.raycastTarget = true;
        var fillArea = Rect(area, "Fill Area", Vector2.zero, new Vector2(size.x - 40, 14));
        var fill = Image(fillArea, "Fill", Vector2.zero, Vector2.zero, Blue);
        Stretch(fill.rectTransform);
        var handleArea = Rect(area, "Handle Slide Area", Vector2.zero, new Vector2(size.x - 40, size.y));
        var handle = Image(handleArea, "Handle", Vector2.zero, new Vector2(40, 0), Color.white);
        handle.sprite = knob;
        handle.type = UnityEngine.UI.Image.Type.Simple;
        handle.raycastTarget = true;
        handle.rectTransform.anchorMin = new Vector2(0, 0);
        handle.rectTransform.anchorMax = new Vector2(0, 1);
        var slider = area.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.colors = Colors(Color.white);
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    static void Toggle(Transform parent, Vector2 pos, Vector2 size)
    {
        var bg = Image(parent, "Toggle", pos, size, Control);
        bg.raycastTarget = true;
        var fill = Image(bg.transform, "On", Vector2.zero, Vector2.zero, Blue);
        Stretch(fill.rectTransform, 4);
        Text(bg.transform, "Label", Vector2.zero, size, "OFF", 26, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        var toggle = bg.gameObject.AddComponent<UnityEngine.UI.Toggle>();
        toggle.targetGraphic = bg;
        toggle.graphic = fill;
        toggle.colors = Colors(Color.white);   // bg image already has the dark colour
        toggle.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    static void Stretch(RectTransform t, float inset = 0)
    {
        t.anchorMin = Vector2.zero;
        t.anchorMax = Vector2.one;
        t.offsetMin = new Vector2(inset, inset);
        t.offsetMax = new Vector2(-inset, -inset);
    }

    // URP Unlit, transparent black at 70%.
    static Material BackdropMaterial()
    {
        const string path = "Assets/Materials/PitStop/M_MenuBackdrop.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetFloat("_Surface", 1f);                 // transparent
        mat.SetFloat("_Blend", 0f);                   // alpha
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.7f));
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
