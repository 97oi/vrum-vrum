using UnityEngine;

[RequireComponent(typeof(VanDrive))]
public class Zvuki : MonoBehaviour
{
    [SerializeField] AudioClip braking, leaves;
    [SerializeField] AudioClip[] looseGravel = System.Array.Empty<AudioClip>();
    [SerializeField] AudioClip impactTap = null, impactHard = null;

    VanDrive car;
    ForestRace race;
    [Header("Audio sources")]
    [SerializeField] AudioSource[] engines = System.Array.Empty<AudioSource>();
    [SerializeField] AudioSource roll, slide, forest, roadEffects, engineStart, leafEffects, impacts;
    [Header("Sound mix")]
    [SerializeField, Range(0f, 1f)] float ignitionVolume = 0.26f, engineIdleVolume = 0.15f, engineThrottleVolume = 0.13f;
    [SerializeField, Range(0f, 1f)] float tyreVolume = 0.37f, offRoadTyreVolume = 0.51f, slideVolume = 0.40f;
    [SerializeField, Range(0f, 1f)] float forestIdleVolume = 0.105f, forestDrivingVolume = 0.055f;
    float revs, engineLevel, idleStartsAt, nextLeaves, nextGravel;
    float nextImpactSound;
    bool wasBraking;

    void Awake()
    {
        car = GetComponent<VanDrive>();
        race = GetComponent<ForestRace>();
    }

    void OnEnable()
    {
        foreach (var engine in engines) PlayLoop(engine);
        PlayLoop(roll);
        PlayLoop(slide);
        PlayLoop(forest);
        revs = engineLevel = 0f;
        wasBraking = false;
        idleStartsAt = Time.time + (engineStart.clip ? 0.28f : 0f);
        nextLeaves = Time.time + Random.Range(12f, 20f);
        nextGravel = Time.time;
        nextImpactSound = Time.time;
        engineStart.volume = ignitionVolume;
        if (engineStart.clip) engineStart.Play();
    }

    static void PlayLoop(AudioSource source)
    {
        source.volume = 0f;
        if (source.clip) source.Play();
    }

    void OnDisable()
    {
        foreach (var engine in engines) engine.Stop();
        roll.Stop();
        slide.Stop();
        forest.Stop();
        roadEffects.Stop();
        engineStart.Stop();
        leafEffects.Stop();
        impacts.Stop();
    }

    public void PlayImpact(float speed, Vector3 localNormal)
    {
        if (!isActiveAndEnabled || !impacts || speed < 0.9f || Time.time < nextImpactSound) return;
        var clip = speed >= 5.5f && impactHard ? impactHard : impactTap;
        if (!clip) return;
        nextImpactSound = Time.time + 0.20f;
        float force = Mathf.InverseLerp(0.9f, 10f, speed);
        impacts.transform.localPosition = new Vector3(-localNormal.x * 0.5f, 0.12f, -localNormal.z * 0.48f);
        impacts.PlayOneShot(clip, Mathf.Lerp(0.23f, 0.72f, force));
    }

    void Update()
    {
        float speed = car.Speed;
        float speedRatio = Mathf.InverseLerp(0f, car.maxSpeed, speed);
        bool driving = !race || (!race.CountingDown && !race.Ended);
        bool offRoad = race && race.OffRoad;
        bool engineRunning = !race || race.Health > 0;
        float gas = driving ? car.Gas : 0f;
        int gear = car.SelectedGear;
        float gearSpeed = gear < 0 ? car.reverseSpeed * 1.4f
            : car.UsingWheel ? 9f + 4f * (gear - 1) : car.maxSpeed;
        float movingRevs = Mathf.InverseLerp(0f, gearSpeed, speed) * 0.80f + gas * 0.28f;
        float freeRevs = gear == 0 ? gas * 0.72f : Mathf.Lerp(movingRevs, gas * 0.72f, car.Clutch);
        revs = Mathf.MoveTowards(revs, Mathf.Clamp01(freeRevs), 1.8f * Time.deltaTime);

        float engineTarget = engineRunning && Time.time >= idleStartsAt ? Mathf.Clamp01(engineIdleVolume + gas * engineThrottleVolume) : 0f;
        engineLevel = Mathf.MoveTowards(engineLevel, engineTarget, 0.30f * Time.deltaTime);
        float engineLayer = revs * (engines.Length - 1);
        for (int i = 0; i < engines.Length; i++)
        {
            float blend = Mathf.Max(0f, 1f - Mathf.Abs(engineLayer - i));
            engines[i].volume = engineLevel * Mathf.Sqrt(blend);
            engines[i].pitch = Mathf.Lerp(0.94f, 1.20f, revs);
        }

        float rolling = Mathf.InverseLerp(0.6f, 17f, speed);
        float sliding = driving ? Mathf.InverseLerp(0.30f, 0.85f, car.Drift) * Mathf.InverseLerp(3f, 10f, speed) : 0f;
        SetLoop(roll, rolling * (offRoad ? offRoadTyreVolume : tyreVolume), Mathf.Lerp(0.77f, 1.16f, speedRatio));
        SetLoop(slide, sliding * slideVolume, Mathf.Lerp(0.91f, 1.12f, speedRatio));
        SetLoop(forest, Mathf.Lerp(forestIdleVolume, forestDrivingVolume, speedRatio), 1f);
        PlayEffects(driving, offRoad, speed, speedRatio);
    }

    static void SetLoop(AudioSource source, float level, float pitch)
    {
        source.volume = Mathf.MoveTowards(source.volume, level, 1.8f * Time.deltaTime);
        source.pitch = pitch;
    }

    void PlayEffects(bool driving, bool offRoad, float speed, float speedRatio)
    {
        bool hardBrake = driving && (car.Brake > 0.55f || car.Handbraking);
        if (hardBrake && !wasBraking && speed > 6f && braking)
            roadEffects.PlayOneShot(braking, Mathf.Lerp(0.13f, 0.31f, speedRatio));
        wasBraking = hardBrake;

        if (driving && offRoad && speed > 2.5f && looseGravel.Length > 0 && Time.time >= nextGravel)
        {
            nextGravel = Time.time + Random.Range(2.2f, 3.8f);
            var clip = looseGravel[Random.Range(0, looseGravel.Length)];
            if (clip) roadEffects.PlayOneShot(clip, 0.18f);
        }
        if (leaves && Time.time >= nextLeaves)
        {
            nextLeaves = Time.time + Random.Range(16f, 32f);
            leafEffects.transform.localPosition = new Vector3(Random.value < 0.5f ? -1.65f : 1.65f, 0.45f, -0.3f);
            leafEffects.PlayOneShot(leaves, Mathf.Lerp(0.12f, 0.06f, speedRatio));
        }
    }
}
