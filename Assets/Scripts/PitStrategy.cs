using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Race strategy: the compound the team has called for this stop, shown on the pit board
/// ("BOX: MEDIUM" in the compound colour on the timing stand screen). The car arrives on a different one.
/// Front wing damage: the next car arrives with a damaged wing when DamageNextCar is set (one car, then it resets)
/// or by damageChance; while that car is coming in / in the box with the damaged wing on, the board shows
/// "FRONT WING" in orange.
/// </summary>
public class PitStrategy : MonoBehaviour
{
    [SerializeField] TyreCompound calledCompound = TyreCompound.Medium;
    [SerializeField] TextMeshPro pitBoard;
    [SerializeField] TextMeshPro wingLine;             // "FRONT WING" under "BOX: ..."
    [SerializeField] PitCarController car;
    [SerializeField, Range(0, 1)] float damageChance = 0f;

    public UnityEvent OnCallChanged;

    public TyreCompound CalledCompound => calledCompound;

    /// <summary>Next car arrives with a damaged front wing (one car; cleared when it arrives).</summary>
    public bool DamageNextCar { get; set; }

    /// <summary>What the car comes in on: Soft, or Medium when Soft is the call.</summary>
    public TyreCompound ArrivalCompound => calledCompound == TyreCompound.Soft ? TyreCompound.Medium : TyreCompound.Soft;

    void Start() => UpdateBoard();

    void Update()
    {
        if (wingLine == null) return;
        bool show = car.FrontWing.HasDamagedWing &&
                    (car.State == PitCarController.CarState.Arriving || car.State == PitCarController.CarState.Stopped);
        if (wingLine.enabled != show) wingLine.enabled = show;
    }

    [ContextMenu("Cycle Call")]
    public void CycleCall() => SetCall(calledCompound.Next());

    [ContextMenu("Toggle Damage Next Car")]
    public void ToggleDamageNextCar() => DamageNextCar = !DamageNextCar;

    /// <summary>Called as a car's wing is fitted on arrival: damaged this time? Uses up DamageNextCar.</summary>
    public bool TakeDamageRoll()
    {
        bool damaged = DamageNextCar || Random.value < damageChance;
        DamageNextCar = false;
        return damaged;
    }

    public void SetCall(TyreCompound compound)
    {
        calledCompound = compound;
        UpdateBoard();
        OnCallChanged?.Invoke();
    }

    void UpdateBoard()
    {
        if (pitBoard == null) return;
        pitBoard.text = "BOX: " + calledCompound.Upper();
        pitBoard.color = calledCompound.Colour();
    }
}
