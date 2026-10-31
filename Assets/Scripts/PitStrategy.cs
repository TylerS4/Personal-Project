using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Race strategy: the compound the team has called for this stop, shown on the pit board
/// ("BOX: MEDIUM" in the compound colour on the timing stand screen). The car arrives on a different one.
/// </summary>
public class PitStrategy : MonoBehaviour
{
    [SerializeField] TyreCompound calledCompound = TyreCompound.Medium;
    [SerializeField] TextMeshPro pitBoard;

    public UnityEvent OnCallChanged;

    public TyreCompound CalledCompound => calledCompound;

    /// <summary>What the car comes in on: Soft, or Medium when Soft is the call.</summary>
    public TyreCompound ArrivalCompound => calledCompound == TyreCompound.Soft ? TyreCompound.Medium : TyreCompound.Soft;

    void Start() => UpdateBoard();

    [ContextMenu("Cycle Call")]
    public void CycleCall() => SetCall(calledCompound.Next());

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
