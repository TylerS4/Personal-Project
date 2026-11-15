using UnityEngine;

/// <summary>
/// Data on a wheel prefab: front or rear size, tyre compound, the visible hub nut and the nut point on its outer face
/// (forward = outward along the axle, i.e. the direction the wheel gun must come from, reversed).
/// SetCompound swaps the tyre stripe material and, for Inter/Wet, the grooved render mesh. The collider stays on the
/// slick mesh: the grooved mesh is too detailed for a convex hull (> 255 faces, Unity builds a partial hull), and its
/// outline is the same. Same pivot, bounds and nut position, so NutPoint and grabbing don't change.
/// The Nut child (pivot = wheel centre, axle = local X, outward = -X) sits flush when tight and backed out when loose;
/// NutPoint is its child, so the gun lines up with it in both states. A new wheel starts with the nut backed out.
/// </summary>
public class WheelInfo : MonoBehaviour
{
    public enum WheelSize { Front, Rear }

    const int CompoundSlot = 1;                        // material slot 1 = F1_TyreCompound on both meshes

    public WheelSize size;
    public TyreCompound compound;
    public bool used;                                  // has been on a car on track (race housekeeping clears these)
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
