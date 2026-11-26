using UnityEngine;

/// <summary>
/// Every effect's amount in one asset (Assets/Settings/EffectsSettings.asset, made by EffectsBuilder). Counts are for
/// Options > DISPLAY > Effects = HIGH; LOW multiplies them by lowScale, OFF shows nothing. The Quest defaults to LOW.
/// </summary>
[CreateAssetMenu(menuName = "Pit Stop/Effects Settings")]
public class EffectsSettings : ScriptableObject
{
    [Range(0f, 1f)] public float lowScale = 0.35f;

    [Header("Wheel gun")]
    public float sparksPerSecond = 140f;       // while the gun runs on a nut
    public int nutDoneBurst = 16;
    public float exhaustPerSecond = 14f;       // air puff at the back of the gun while the trigger is held

    [Header("Cars")]
    public float launchSmokePerSecond = 70f;   // per rear wheel, for launchTime after the release
    public float launchTime = 1.0f;
    public float wetLaunchFactor = 0.12f;      // on a wet lane / grooved tyres: almost no smoke
    public int arrivalDust = 10;               // per front wheel when a car stops
    public float brakeGlowTime = 5f;           // s the discs glow after a stop
    public float rubberMarkFade = 30f;         // s

    [Header("Rain")]
    public float sprayPerMetre = 1.6f;         // per metre driven, at full wetness
    public float dripsPerSecond = 40f;         // garage door edge, heavy rain
    public float splashesPerSecond = 30f;      // lane near the player, heavy rain

    [Header("Wheels / wing")]
    public int hardHitDust = 8;
    public int wingShards = 10;
}
