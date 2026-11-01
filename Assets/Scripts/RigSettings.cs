using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Applies the COMFORT / BODY / haptics settings to the starter rig (on the XR Origin):
/// - which stick moves (dominant hand turns + teleports, the other hand moves; move off = both teleport + turn),
///   snap vs smooth turn, snap angle, smooth turn speed, move speed (x0.6 / x1 / x1.5 of the rig's own speed),
/// - comfort vignette (starter-asset TunnelingVignette under the camera: off / low / high),
/// - seated mode (camera offset raised by SeatedOffset), haptics on/off + strength (HapticImpulsePlayer multiplier).
/// Also pauses locomotion while the Options menu is open (both locomotion action maps off).
/// </summary>
public class RigSettings : MonoBehaviour
{
    [SerializeField] XROrigin origin;
    [SerializeField] ControllerInputActionManager leftController;
    [SerializeField] ControllerInputActionManager rightController;
    [SerializeField] SnapTurnProvider snapTurn;
    [SerializeField] ContinuousTurnProvider smoothTurn;
    [SerializeField] ContinuousMoveProvider move;
    [SerializeField] TunnelingVignetteController vignette;
    [SerializeField] HapticImpulsePlayer[] haptics;
    [SerializeField] InputActionManager inputActions;   // the rig's XRI Default Input Actions

    float baseMoveSpeed;
    bool locomotionPaused;

    public float CurrentMoveSpeed => move.moveSpeed;
    public float CurrentSnapAngle => snapTurn.turnAmount;
    public float SeatOffsetApplied { get; private set; }

    void Awake() => baseMoveSpeed = move.moveSpeed;

    void OnEnable()
    {
        GameSettings.Changed += OnChanged;
        Apply();
    }

    void OnDisable() => GameSettings.Changed -= OnChanged;

    void OnChanged(string key) => Apply();

    // ControllerInputActionManager enables its actions in Start; apply once more after it.
    void Start() => Apply();

    void Apply()
    {
        // Sticks: the non-dominant hand moves (if move is on); the dominant hand teleports and turns.
        bool move = GameSettings.MoveEnabled;
        bool leftDominant = GameSettings.DominantHand == GameSettings.Hand.Left;
        bool smooth = GameSettings.Turn == GameSettings.TurnMode.Smooth;
        if (!locomotionPaused)
        {
            leftController.smoothTurnEnabled = smooth;
            rightController.smoothTurnEnabled = smooth;
            leftController.smoothMotionEnabled = move && !leftDominant;
            rightController.smoothMotionEnabled = move && leftDominant;
        }
        snapTurn.turnAmount = GameSettings.SnapAngle;
        smoothTurn.turnSpeed = GameSettings.SmoothTurnSpeed;
        this.move.moveSpeed = baseMoveSpeed * (GameSettings.MoveSpeed == GameSettings.Speed.Slow ? 0.6f
                                             : GameSettings.MoveSpeed == GameSettings.Speed.Fast ? 1.5f : 1f);

        // Vignette: smaller aperture = stronger effect.
        var level = GameSettings.Vignette;
        vignette.gameObject.SetActive(level != GameSettings.Level.Off);
        vignette.defaultParameters.apertureSize = level == GameSettings.Level.High ? 0.55f : 0.8f;
        vignette.defaultParameters.featheringEffect = level == GameSettings.Level.High ? 0.15f : 0.25f;

        float amp = GameSettings.Haptics ? Mathf.Clamp01(GameSettings.HapticStrength) : 0f;
        foreach (var h in haptics) if (h != null) h.amplitudeMultiplier = amp;
    }

    // Seated: raise the camera offset. Enforced every frame because XROrigin resets the offset when tracking changes.
    void LateUpdate()
    {
        float baseOffset = origin.CurrentTrackingOriginMode == UnityEngine.XR.TrackingOriginModeFlags.Floor ? 0f : origin.CameraYOffset;
        SeatOffsetApplied = GameSettings.Seated ? GameSettings.SeatedOffset : 0f;
        var offset = origin.CameraFloorOffsetObject.transform;
        var p = offset.localPosition;
        float y = baseOffset + SeatOffsetApplied;
        if (!Mathf.Approximately(p.y, y)) offset.localPosition = new Vector3(p.x, y, p.z);
    }

    /// <summary>Menu open: sticks do nothing (move, turn and teleport maps off). Closed: back to the settings.</summary>
    public void SetLocomotionPaused(bool paused)
    {
        locomotionPaused = paused;
        foreach (var asset in inputActions.actionAssets)
            foreach (var map in new[] { "XRI Left Locomotion", "XRI Right Locomotion" })
            {
                var m = asset.FindActionMap(map);
                if (m == null) continue;
                if (paused) m.Disable(); else m.Enable();
            }
        if (!paused) Apply();   // re-runs the controllers' own enable/disable rules for the actions
    }

    /// <summary>Head height above the rig floor without the seated lift (for "Calibrate height").</summary>
    public float StandingHeadHeight => origin.Camera.transform.position.y - origin.transform.position.y - SeatOffsetApplied;
}
