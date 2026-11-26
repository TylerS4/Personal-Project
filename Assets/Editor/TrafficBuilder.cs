using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the pit lane / main straight traffic (roadmap prompt 4, runtime: Assets/Scripts/Race/PitLaneTraffic.cs):
/// pooled F1_Car_LOD instances under "--- CARS ---/Traffic" (6 for the straight with an engine loop each, 6 for the
/// neighbour stops), a car-number TextMeshPro on each nose (shown for our cars), and per neighbour box a light bar under
/// the garage fascia and a quiet 3D source for the gun and jack sounds. Not static (everything moves or switches).
/// </summary>
public static class TrafficBuilder
{
    const string CarModels = "Assets/Models/F1Car/";
    static readonly string[] TeamColours = { "Blue", "Green", "Red", "Orange", "Yellow" };   // RaceTuning team order

    public static PitLaneTraffic Build(Transform systems, Transform cars, RaceDirector director, PitBox box, float[] neighbourX)
    {
        var root = RaceBuilder.Group("PitLaneTraffic", systems);
        var traffic = root.gameObject.AddComponent<PitLaneTraffic>();
        var carRoot = RaceBuilder.Group("Traffic", cars);

        var straight = new Object[6];
        var lane = new Object[6];
        var engine = PitAudioSetup.Clip("engine_limiter_loop.wav");
        for (int i = 0; i < straight.Length; i++)
        {
            var c = LodCar(carRoot, "Straight_" + i, castShadows: !BuildPlatform.IsQuest);
            var src = PitAudioSetup.AddSource(c.gameObject, "Car", 6f, 160f, doppler: 1f, volume: 0.8f);
            src.clip = engine;
            src.loop = true;
            src.playOnAwake = false;
            src.pitch = 1.35f;                                   // racing revs, higher than the pit-lane limiter
            straight[i] = c;
        }
        for (int i = 0; i < lane.Length; i++) lane[i] = LodCar(carRoot, "Lane_" + i, castShadows: true);

        // Neighbour boxes (teams 1..4 = Verdant, Scarlet Forge, Ember Racing, Solaris GP at x -24, -12, 12, 24).
        var lights = new Object[neighbourX.Length];
        var audio = new Object[neighbourX.Length];
        var off = AssetDatabase.LoadAssetAtPath<Material>(CarModels + "Materials/F1_Lamp_Off.mat");
        for (int i = 0; i < neighbourX.Length; i++)
        {
            float x = neighbourX[i];
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "BoxLight_" + i;
            bar.transform.SetParent(root, false);
            bar.transform.position = new Vector3(x, 3.35f, -3.84f);              // under the garage fascia, facing the lane
            bar.transform.localScale = new Vector3(2.4f, 0.1f, 0.08f);
            Object.DestroyImmediate(bar.GetComponent<Collider>());
            var r = bar.GetComponent<Renderer>();
            r.sharedMaterial = off;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lights[i] = r;
            var sound = RaceBuilder.Group("BoxSound_" + i, root);
            sound.position = new Vector3(x, 0.8f, -0.5f);
            audio[i] = PitAudioSetup.AddSource(sound.gameObject, "SFX", 2f, 45f, volume: 0.35f);
        }

        var teamMats = new Object[TeamColours.Length];
        for (int t = 0; t < TeamColours.Length; t++)
            teamMats[t] = AssetDatabase.LoadAssetAtPath<Material>($"{CarModels}Materials/F1_Team_{TeamColours[t]}.mat");

        RaceBuilder.Set(traffic, ("director", director), ("box", box), ("engineLoop", engine),
            ("lightOff", off), ("lightOn", AssetDatabase.LoadAssetAtPath<Material>(CarModels + "Materials/F1_Lamp_Amber.mat")),
            ("gunBrrap", PitAudioSetup.Clip("gun_brrap.wav")), ("jackClunk", PitAudioSetup.Clip("impactMetal_heavy_000.ogg")));
        RaceBuilder.SetArray(traffic, "straightPool", straight);
        RaceBuilder.SetArray(traffic, "lanePool", lane);
        RaceBuilder.SetArray(traffic, "teamMaterials", teamMats);
        RaceBuilder.SetArray(traffic, "boxLights", lights);
        RaceBuilder.SetArray(traffic, "boxAudio", audio);
        var so = new SerializedObject(traffic);
        var bx = so.FindProperty("boxX");
        bx.arraySize = neighbourX.Length;
        for (int i = 0; i < neighbourX.Length; i++) bx.GetArrayElementAtIndex(i).floatValue = neighbourX[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        return traffic;
    }

    // One pooled LOD car (one mesh, its "F1_Team" slot gets the team colour at runtime), inactive, with a car number on
    // the nose top (shown only for our cars).
    static Transform LodCar(Transform parent, string name, bool castShadows)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CarModels + "F1_Car_LOD.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        go.transform.position = new Vector3(0, -50f, 0);
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;

        var tmp = new GameObject("Number", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        tmp.transform.SetParent(go.transform, false);
        Vector3 noseNormal = new Vector3(0, 1f, 0.168f).normalized;           // same placement as the real cars' nose number
        tmp.transform.localPosition = new Vector3(0, 0.55f, 1.72f);
        tmp.transform.localRotation = Quaternion.LookRotation(-noseNormal, new Vector3(0, 0.168f, -1f));
        tmp.text = "1";
        tmp.fontSize = 0.16f * 12f;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(0.2f, 0.22f);
        var tr = tmp.GetComponent<Renderer>();
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tmp.gameObject.SetActive(false);
        go.SetActive(false);
        return go.transform;
    }
}
