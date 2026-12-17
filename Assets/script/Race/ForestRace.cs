using UnityEngine;
using UnityEngine.InputSystem;
using G29 = LogitechG29.Runtime.LogitechG29;

[RequireComponent(typeof(VanDrive))]
public class ForestRace : MonoBehaviour
{
    public Ochki game;
    public Spavn spawner;
    [SerializeField] Transform treeColliders;

    const float CheckpointHalfWidth = 2.7f + 0.9f; // Половина ширины дороги и запас на обочине.
    Rigidbody body;
    CarTelemetryHandler telemetry;
    Zvuki carAudio;
    VestHaptics vest;
    double raceStartTime;
    float nextImpact, offRoadTime, warningUntil;
    bool started, pauseHeld;
    float previousTimeScale;
    bool previousAudioPause;
    float finalTime;
    LapProgress lap;
    const string BestTimeKey = "FarshMatch.Map1.BestLap";

    public int Health { get; private set; } = 100;
    public int CountdownSeconds => Mathf.Max(0, Mathf.CeilToInt((float)(raceStartTime - Time.timeAsDouble)));
    public bool CountingDown => CountdownSeconds > 0;
    public bool Ended { get; private set; }
    public bool Paused { get; private set; }
    public bool Completed { get; private set; }
    public bool NewRecord { get; private set; }
    public float BestTime { get; private set; }
    public float Elapsed => Ended ? finalTime : Mathf.Max(0, (float)(Time.timeAsDouble - raceStartTime));
    public int PassedCheckpoints => lap?.Passed ?? 0;
    public string Progress => $"{PassedCheckpoints}/{LapProgress.GateCount}";
    public bool OffRoad => offRoadTime >= 0.35f;
    public float Steering => Mathf.Lerp(0.45f, 1f, Health / 100f);
    public float Traction => Mathf.Lerp(0.35f, 1f, Health / 100f);

    public string StatusMessage => Time.time < warningUntil ? "съезд: −50" : null;
    void Awake()
    {
        body = GetComponent<Rigidbody>();
        telemetry = GetComponent<CarTelemetryHandler>();
        carAudio = GetComponent<Zvuki>();
        vest = GetComponent<VestHaptics>();
        BestTime = PlayerPrefs.GetFloat(BestTimeKey);
        raceStartTime = Time.timeAsDouble + 3;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        var wheel = InputSystem.GetDevice<G29>();
        bool pausePressed = (keyboard != null && keyboard.escapeKey.isPressed)
            || (wheel != null && wheel.enabled
                ? wheel.EnterSpin.isPressed
                : G29.IsSdkButtonPressed(G29.G29Button.EnterSpin));
        if (pausePressed && !pauseHeld && !Ended) TogglePause();
        pauseHeld = pausePressed;
        if (Paused || started || CountingDown || Ended || !game || !spawner || !spawner.ground) return;

        started = true;
        if (spawner.Circuit?.Length >= 40)
            lap = new LapProgress(spawner.Circuit, body.position, transform.forward, CheckpointHalfWidth);
        else Debug.LogError("Не найдена замкнутая трасса для контрольных точек.", this);
    }

    void TogglePause()
    {
        if (Paused)
        {
            Resume();
            return;
        }

        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        Paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        if (telemetry) telemetry.ResetMotion();
    }

    public void Resume()
    {
        if (!Paused) return;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        Paused = false;
    }

    void OnDisable() => Resume();

    void FixedUpdate()
    {
        if (!started || Ended) return;
        CheckRoad(Time.fixedDeltaTime);
        if (lap != null && lap.Advance(body.position)) Finish(true);
    }

    void CheckRoad(float dt)
    {
        if (spawner.IsOnRoad(body.position))
        {
            offRoadTime = 0f;
            return;
        }

        bool wasOffRoad = OffRoad;
        offRoadTime += dt;
        if (!wasOffRoad && OffRoad)
        {
            game.score -= 50;
            game.mistakes++;
            warningUntil = Time.time + 1.5f;
        }
    }

    void OnCollisionEnter(Collision hit)
    {
        bool hitTree = treeColliders && hit.collider is CapsuleCollider && hit.collider.transform.IsChildOf(treeColliders);
        float impact = 0f, bump = 0f;
        Vector3 hitDirection = Vector3.zero;
        for (int i = 0; i < hit.contactCount; i++)
        {
            Vector3 normal = hit.GetContact(i).normal;
            if (hitTree)
            {
                normal.y = 0f;
                if (normal.sqrMagnitude < 0.04f) continue;
                normal.Normalize();
            }
            else
            {
                if (normal.y > 0.65f) bump = Mathf.Max(bump, Mathf.Abs(hit.relativeVelocity.y));
                if (Mathf.Abs(normal.y) >= 0.45f) continue;
            }
            float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, normal));
            if (speed <= impact) continue;
            impact = speed;
            hitDirection = normal;
        }
        TakeImpact(impact, hitDirection);
        if (started && vest && bump > 0f) vest.Bump(bump);
    }

    void TakeImpact(float speed, Vector3 hitDirection)
    {
        if (!started || Ended || speed < 0.9f) return;
        Vector3 localHit = transform.InverseTransformDirection(hitDirection);
        if (carAudio) carAudio.PlayImpact(speed, localHit);
        if (speed < 1.8f || Time.time < nextImpact) return;
        nextImpact = Time.time + 0.35f;
        Health = Mathf.Max(0, Health - Mathf.RoundToInt(Mathf.Clamp(speed * 1.9f, 4f, 18f)));
        if (vest) vest.Impact(speed, localHit);
        if (telemetry)
        {
            float strength = Mathf.Min(speed * 0.56f, 6f);
            telemetry.AddImpact(-localHit.z * strength, -localHit.x * strength, sustain: true);
        }
        if (Health == 0) Finish(false);
    }

    void Finish(bool completed)
    {
        finalTime = Elapsed;
        Ended = true;
        Completed = completed;
        game.finished = true;
        if (!completed || (BestTime > 0 && finalTime >= BestTime)) return;
        BestTime = finalTime;
        NewRecord = true;
        PlayerPrefs.SetFloat(BestTimeKey, finalTime);
        PlayerPrefs.Save();
    }
}
