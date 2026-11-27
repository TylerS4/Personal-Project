using UnityEngine;

/// <summary>
/// Flap adjuster on a front wing endplate (a small knob; local +Y = outward axis). The flap wrench engages when its
/// tip is within engageDistance of the knob and it points into it (within engageAngle). Then turning the wrench
/// about the knob's axis clicks the wing's flap setting: every degreesPerClick of turn = one click; clockwise as
/// seen from outside = plus, anticlockwise = minus. Each click ticks the wrench (haptic + click sound); turning past
/// the end of the range gives a dull tick and no change.
/// </summary>
public class FlapAdjuster : MonoBehaviour
{
    [SerializeField] WingFlap wing;
    [SerializeField] Renderer knob;
    [SerializeField] float engageDistance = 0.045f;
    [SerializeField] float engageAngle = 35f;
    [SerializeField] float degreesPerClick = 45f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly Color Idle = new Color(0.75f, 0.75f, 0.78f), Active = new Color(1f, 0.85f, 0.2f);

    public bool Engaged { get; private set; }
    public WingFlap Wing => wing;

    Vector3 lastHandle;
    float turned;                                      // degrees about the outward axis since the last click
    MaterialPropertyBlock block;

    Vector3 Outward => transform.up;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        Tint(false);
    }

    void Update()
    {
        var w = FlapWrench.Current;
        bool engage = w != null && w.IsHeld && w.Tip != null &&
                      Vector3.Distance(w.Tip.position, transform.position) < engageDistance &&
                      Vector3.Angle(w.Axis, -Outward) < engageAngle;
        if (engage != Engaged)
        {
            Engaged = engage;
            Tint(engage);
            if (engage) { lastHandle = Handle(w); turned = 0f; w.Engage(this); }
            else if (w != null) w.Disengage(this);
        }
        if (!Engaged) return;

        Vector3 h = Handle(w);
        if (h.sqrMagnitude > 1e-6f && lastHandle.sqrMagnitude > 1e-6f) Twist(Vector3.SignedAngle(lastHandle, h, Outward), w);
        lastHandle = h;
    }

    // The wrench's T-handle direction in the plane of the knob.
    Vector3 Handle(FlapWrench w) => Vector3.ProjectOnPlane(w.HandleAxis, Outward).normalized;

    /// <summary>Turn by `degrees` about the outward axis (positive = anticlockwise as seen from outside = minus).
    /// Used by the tracking above and by tests / the scripted crew.</summary>
    public void Twist(float degrees, FlapWrench w = null)
    {
        turned += degrees;
        while (turned <= -degreesPerClick) { turned += degreesPerClick; Step(+1, w); }
        while (turned >= degreesPerClick) { turned -= degreesPerClick; Step(-1, w); }
    }

    void Step(int direction, FlapWrench w)
    {
        bool ok = wing.Click(direction);
        if (w == null) w = FlapWrench.Current;
        if (w != null) w.Tick(ok);
    }

    void Tint(bool on)
    {
        if (knob == null) return;
        knob.GetPropertyBlock(block);
        block.SetColor(BaseColorId, on ? Active : Idle);
        knob.SetPropertyBlock(block);
    }
}
