using UnityEngine;

/// <summary>
/// Data on a wheel prefab: front or rear size, tyre compound, and the nut point on its outer face
/// (forward = outward along the axle, i.e. the direction the wheel gun must come from, reversed).
/// SetCompound swaps the tyre stripe material and, for Inter/Wet, the grooved render mesh. The collider stays on the
/// slick mesh: the grooved mesh is too detailed for a convex hull (> 255 faces, Unity builds a partial hull), and its
/// outline is the same. Same pivot, bounds and nut position, so NutPoint and grabbing don't change.
/// </summary>
public class WheelInfo : MonoBehaviour
{
    public enum WheelSize { Front, Rear }

    const int CompoundSlot = 1;                        // material slot 1 = F1_TyreCompound on both meshes

    public WheelSize size;
    public TyreCompound compound;
    public Transform nutPoint;

    [SerializeField] Mesh slickMesh;
    [SerializeField] Mesh groovedMesh;
    [SerializeField] Material[] compoundMaterials;     // F1_Tyre_Soft/Medium/Hard/Inter/Wet, in enum order

    public void SetCompound(TyreCompound c)
    {
        compound = c;
        GetComponent<MeshFilter>().sharedMesh = c.IsGrooved() ? groovedMesh : slickMesh;
        var mr = GetComponent<MeshRenderer>();
        var mats = mr.sharedMaterials;
        mats[CompoundSlot] = compoundMaterials[(int)c];
        mr.sharedMaterials = mats;
    }
}
