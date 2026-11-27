using UnityEngine;

/// <summary>
/// The scene's view of our team's tyre allocation (the race sim's RaceSim.OurTyres). The tyre wall takes wheels from it
/// one at a time and puts unused ones back. No race (practice) = unlimited; Easy races are unlimited but still count.
/// </summary>
public class TyreAllocation : MonoBehaviour
{
    [SerializeField] RaceDirector director;

    public static TyreAllocation Instance { get; private set; }

    void Awake() => Instance = this;

    TeamTyres Team => director != null && director.Sim != null ? director.Sim.OurTyres : null;

    /// <summary>A race with a limited allocation is running.</summary>
    public bool Limited => Team != null && !Team.unlimited;

    /// <summary>Take one new wheel; false when that compound and size is used up.</summary>
    public bool TryTake(TyreCompound c, WheelInfo.WheelSize size) => Team == null || Team.TakeWheel(c, size == WheelInfo.WheelSize.Front);

    /// <summary>An unused wheel went back onto its stack.</summary>
    public void Return(TyreCompound c, WheelInfo.WheelSize size) { if (Team != null) Team.ReturnWheel(c, size == WheelInfo.WheelSize.Front); }

    /// <summary>New wheels left (-1 = unlimited).</summary>
    public int Left(TyreCompound c, WheelInfo.WheelSize size) => Limited ? Team.Left(c, size == WheelInfo.WheelSize.Front) : -1;
    public int Sets(TyreCompound c) => Limited ? Team.NewSets(c) : -1;
}
