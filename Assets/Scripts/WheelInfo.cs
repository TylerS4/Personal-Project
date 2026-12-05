using UnityEngine;

/// <summary>
/// Data on a wheel prefab: front or rear size, tyre compound, the visible hub nut and the nut point on its outer face
/// (forward = outward along the axle, i.e. the direction the wheel gun must come from, reversed).
/// SetCompound swaps the tyre stripe material and, for Inter/Wet, the grooved render mesh. The collider stays on the
/// slick mesh: the grooved mesh is too detailed for a convex hull (> 255 faces, Unity builds a partial hull), and its
/// outline is the same. Same pivot, bounds and nut position, so NutPoint and grabbing don't change.
/// The Nut child (pivot = wheel centre, axle = local X, outward = -X) sits flush when tight and backed out when loose;
/// NutPoint is its child, so the gun lines up with it in both states. A new wheel starts with the nut backed out.
/// Wear (fraction of the compound's life used, from the race sim) stays with the wheel: a used one shows a small dot on
/// its outer sidewall, green under 1/3, yellow, red over 2/3; a new one has none. Fitted = it has been tight on a car.
/// </summary>
public class WheelInfo : MonoBehaviour
{
    public enum WheelSize { Front, Rear }

    const int CompoundSlot = 1;                        // material slot 1 = F1_TyreCompound on both meshes

    public WheelSize size;
    public TyreCompound compound;
    public bool used;                                  // has been on a car on track (race housekeeping clears these)
    public bool fitted;                                // has been tightened on a car (can't go back on the wall)
    [System.NonSerialized] public PitCarController arrivedOn;  // car that came in on this wheel, and on which visit:
    [System.NonSerialized] public int arrivedVisit;            // once taken off, it can't go back on that car in that stop
    [SerializeField] float wear;                       // fraction of the life used (0 = new)
    [SerializeField] Renderer wearDot;                 // small disc on the outer sidewall
    [SerializeField] Material dotGreen, dotYellow, dotRed;
    public float Wear => wear;
    public Transform nut;                              // child "Nut" from the FBX
    public Transform nutPoint;                         // nut tip, child of the nut

    [SerializeField] Mesh slickMesh;
    [SerializeField] Mesh groovedMesh;
    [SerializeField] Material[] compoundMaterials;     // F1_Tyre_Soft/Medium/Hard/Inter/Wet, in enum order
    [SerializeField] float nutBackOut = 0.03f;         // m the loose nut stands out from flush

    Vector3 nutRestPos;
    Quaternion nutRestRot;

    void Awake()
    {
        nutRestPos = nut.localPosition;
        nutRestRot = nut.localRotation;
        SetNut(1f, 0f);
        SetWear(wear);
    }

    /// <summary>The wheel's wear (fraction of its life used); shows the sidewall dot when it's above 1 %.</summary>
    public void SetWear(float w)
    {
        wear = Mathf.Max(0f, w);
        if (wearDot == null) return;
        bool show = wear > 0.01f;
        wearDot.enabled = show;
        if (show) wearDot.sharedMaterial = wear < 1f / 3f ? dotGreen : wear < 2f / 3f ? dotYellow : dotRed;
    }

    public void SetCompound(TyreCompound c)
    {
        compound = c;
        GetComponent<MeshFilter>().sharedMesh = c.IsGrooved() ? groovedMesh : slickMesh;
        var mr = GetComponent<MeshRenderer>();
        var mats = mr.sharedMaterials;
        mats[CompoundSlot] = compoundMaterials[(int)c];
        mr.sharedMaterials = mats;
    }

    /// <summary>Nut pose: out 0 = flush (tight) .. 1 = backed out (loose), turned by spinDegrees about the axle.</summary>
    public void SetNut(float out01, float spinDegrees)
    {
        nut.localPosition = nutRestPos + Vector3.left * (nutBackOut * out01);
        nut.localRotation = nutRestRot * Quaternion.AngleAxis(spinDegrees, Vector3.right);
    }
}
