using _2DOF;
using UnityEngine;
using UnityEngine.InputSystem;

public class CarTelemetryHandler : MonoBehaviour
{
    [SerializeField] private Transform vehicleTransform;
    [SerializeField] private new Rigidbody rigidbody;
    public bool sendMotion = true;
    [Range(0f, 13f)] public float maxTilt = 5f;
    public float pitchGain = -4.25f, rollGain = -2.05f, tiltSpeed = 6f;
    const float ImpactHold = 0.55f;
    Vector3 previousVelocity;
    Vector3 filteredAcceleration;
    ForestRace race;
    float pitch, roll;
    float impactPitch, impactRoll, impactHoldRemaining;
    bool appPaused;
    bool showDiagnostics;
    float retryAfter;
    string loggedError;
    bool loggedReady;
    VanDrive driver;
    public float Pitch => pitch;
    public float Roll => roll;
    private SendingData _sendingData;
    public bool ChannelReady => _sendingData != null && _sendingData.ChannelReady;
    public string LastError => _sendingData?.LastError;
    bool MotionAllowed => sendMotion && !appPaused && Application.isFocused && rigidbody
        && (!race || (!race.CountingDown && !race.Ended && !race.Paused));

    void Awake()
    {
        if (!vehicleTransform) vehicleTransform = transform;
        if (!rigidbody) rigidbody = GetComponent<Rigidbody>();
        if (rigidbody) race = rigidbody.GetComponent<ForestRace>();
        if (rigidbody) driver = rigidbody.GetComponent<VanDrive>();
        _sendingData = new SendingData();
    }

    void OnEnable()
    {
        if (_sendingData == null) Awake();
        appPaused = false;
        previousVelocity = rigidbody ? rigidbody.linearVelocity : Vector3.zero;
        filteredAcceleration = Vector3.zero;
        pitch = roll = impactPitch = impactRoll = impactHoldRemaining = 0f;
        _sendingData.SendingStart();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.pauseStateChanged += OnEditorPause;
#endif
    }
    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.pauseStateChanged -= OnEditorPause;
#endif
        _sendingData?.SendingStop();
    }

#if UNITY_EDITOR
    void OnEditorPause(UnityEditor.PauseState state)
    {
        if (state == UnityEditor.PauseState.Paused) _sendingData.ReturnToNeutral();
    }
#endif

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) showDiagnostics = !showDiagnostics;
        if (keyboard != null && keyboard.tKey.wasPressedThisFrame)
        {
            sendMotion = !sendMotion;
            if (!sendMotion) _sendingData.ReturnToNeutral();
            else retryAfter = 0;
        }
        string error = LastError;
        if (ChannelReady && !loggedReady)
        {
            Debug.Log("2DOFMemoryDataGrabber открыт. Ожидание данных на стороне платформы проверяется отдельно.", this);
            loggedError = null;
        }
        loggedReady = ChannelReady;
        if (!sendMotion || error == null || Time.unscaledTime < retryAfter) return;
        if (error != loggedError) Debug.LogWarning("2DOFMemoryDataGrabber: " + error, this);
        loggedError = error;
        retryAfter = Time.unscaledTime + 2f;
        _sendingData.SendingStart();
    }

    void OnGUI()
    {
        if (!showDiagnostics) return;
        string channel = ChannelReady ? "Общая память открыта · приёмник проверяется отдельно" : LastError ?? "Открытие канала";
        string input = driver ? driver.InputStatus : "Управление не найдено";
        string state = MotionAllowed ? "Телеметрия разрешена"
            : !sendMotion ? "Телеметрия выключена (T)" : !Application.isFocused ? "Игра без фокуса"
            : appPaused || (race && race.Paused) ? "Пауза" : "Ожидание заезда";
        GUI.Box(new Rect(16, 16, 560, 135), $"2DOF · {state}\n{channel}\n{input}\n"
            + $"Наклон {pitch:F2}° · крен {roll:F2}° · скорость {(driver ? driver.Speed * 3.6f : 0f):F1} км/ч\nЗанос {(driver ? driver.Drift : 0f):P0} · F3 — скрыть");
    }
    public void AddImpact(float pitchAmount, float rollAmount, bool sustain = false)
    {
        if (!MotionAllowed || !isActiveAndEnabled) return;
        var impact = Vector2.ClampMagnitude(new Vector2(impactPitch + pitchAmount, impactRoll + rollAmount), 6f);
        impactPitch = impact.x;
        impactRoll = impact.y;
        if (sustain) impactHoldRemaining = ImpactHold;
    }
    void FixedUpdate()
    {
        if (!MotionAllowed)
        {
            ResetMotion();
            return;
        }
        Vector3 velocity = rigidbody.linearVelocity;
        float dt = Time.fixedDeltaTime;
        var acceleration = vehicleTransform.InverseTransformDirection((velocity - previousVelocity) / dt);
        previousVelocity = velocity;
        filteredAcceleration = Vector3.Lerp(filteredAcceleration, acceleration, 1f - Mathf.Exp(-dt / 0.10f));
        float limit = Mathf.Clamp(maxTilt, 0f, 13f);
        float step = Mathf.Clamp(tiltSpeed, 0f, 6f) * dt;
        float longitudinal = filteredAcceleration.z * pitchGain;
        if (filteredAcceleration.z < 0f) longitudinal *= 0.8f;
        var requested = Vector2.ClampMagnitude(new Vector2(longitudinal + impactPitch, filteredAcceleration.x * rollGain + impactRoll), limit);
        var tilt = Vector2.MoveTowards(new Vector2(pitch, roll), requested, step);
        pitch = tilt.x;
        roll = tilt.y;
        if (impactHoldRemaining > 0f) impactHoldRemaining = Mathf.Max(0f, impactHoldRemaining - dt);
        else
        {
            impactPitch = Mathf.MoveTowards(impactPitch, 0f, 9f * dt);
            impactRoll = Mathf.MoveTowards(impactRoll, 0f, 9f * dt);
        }
        if (velocity.x * velocity.x + velocity.z * velocity.z < 0.0025f) velocity = Vector3.zero;
        _sendingData.SetMotion(new Vector3(pitch, 0f, roll), velocity);
    }

    internal void ResetMotion()
    {
        _sendingData?.ReturnToNeutral();
        previousVelocity = rigidbody ? rigidbody.linearVelocity : Vector3.zero;
        filteredAcceleration = Vector3.zero;
        pitch = roll = impactPitch = impactRoll = impactHoldRemaining = 0f;
    }
    void OnApplicationFocus(bool focused)
    {
        if (focused || _sendingData == null) return;
        ResetMotion();
        if (sendMotion) Debug.Log("2DOF: игра потеряла фокус, телеметрия возвращается к нулю.", this);
    }
    void OnApplicationPause(bool paused)
    {
        appPaused = paused;
        if (paused) ResetMotion();
    }
}
