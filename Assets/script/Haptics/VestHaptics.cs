using System;
using Bhaptics.SDK2;
using UnityEngine;

[RequireComponent(typeof(ForestRace))]
public sealed class VestHaptics : MonoBehaviour
{
    [SerializeField] string roadBump = "road_bump", drift = "drift", hitTarget = "hit_target";
    [SerializeField] string hitFront = "hit_front", hitRear = "hit_rear", hitLeft = "hit_left", hitRight = "hit_right";
    [SerializeField, Range(0f, 1f)] float intensity = 0.65f;
    ForestRace race;
    VanDrive car;
    bool outputFailed;
    int request = -1;
    float nextDrift, nextBump, nextHit;
    bool CanPlay => !outputFailed && BhapticsSDK2.IsInitialized && isActiveAndEnabled && Application.isFocused && race && !race.Paused && !race.CountingDown && !race.Ended;
    void Awake()
    {
        race = GetComponent<ForestRace>();
        car = GetComponent<VanDrive>();
    }

    void Update()
    {
        if (!CanPlay) { StopCurrent(); return; }
        if (car.Speed < 4f || car.Drift < 0.34f || Time.time < nextDrift || Time.time < nextHit) return;
        nextDrift = Time.time + 0.38f;
        Play(drift, Mathf.Lerp(0.15f, 0.35f, car.Drift));
    }
    internal void Bump(float verticalSpeed)
    {
        if (!CanPlay || verticalSpeed < 1.4f || Time.time < nextBump || Time.time < nextHit) return;
        nextBump = Time.time + 0.35f;
        nextDrift = Mathf.Max(nextDrift, Time.time + 0.24f);
        Play(roadBump, Mathf.Lerp(0.2f, 0.38f, Mathf.InverseLerp(1.4f, 4f, verticalSpeed)));
    }
    internal void Impact(float speed, Vector3 localNormal)
    {
        if (!CanPlay || speed < 1.8f || Time.time < nextHit) return;
        nextHit = Time.time + 0.35f;
        Play(ImpactEvent(localNormal), Mathf.Lerp(0.28f, 1f, Mathf.InverseLerp(1.8f, 13f, speed)), 0.28f, ImpactAngle(localNormal));
    }
    string ImpactEvent(Vector3 localNormal)
    {
        if (Mathf.Abs(localNormal.x) > Mathf.Abs(localNormal.z))
        return localNormal.x > 0f ? hitLeft : hitRight;
        return localNormal.z < 0f ? hitFront : hitRear;
    }
    static float ImpactAngle(Vector3 localNormal)
    {
        if (Mathf.Abs(localNormal.x) > Mathf.Abs(localNormal.z))
        return localNormal.x > 0f ? 90f : 270f;
        return localNormal.z < 0f ? 0f : 180f;
    }
    internal void HitTarget()
    {
        if (!CanPlay || Time.time < nextHit) return;
        nextHit = Time.time + 0.30f;
        Play(hitTarget, 0.52f);
    }
    void Play(string id, float strength, float duration = 1f, float angle = 0f)
    {
        if (string.IsNullOrWhiteSpace(id) || intensity <= 0f) return;
        StopCurrent();
        if (outputFailed) return;
        try
        {
            if (BhapticsLibrary.IsConnect(PositionType.Vest)) request = BhapticsLibrary.PlayParam(id, intensity * strength, duration, angle);
        }
        catch (Exception error) { DisableOutput(error); }
    }
    void StopCurrent()
    {
        if (request < 0) return;
        int previous = request;
        request = -1;
        try { BhapticsLibrary.StopInt(previous); }
        catch (Exception error) { DisableOutput(error); }
    }
    void DisableOutput(Exception error)
    {
        outputFailed = true;
        request = -1;
        Debug.LogWarning("bHaptics: " + error.Message, this);
    }
    void OnDisable() => StopCurrent();
}
