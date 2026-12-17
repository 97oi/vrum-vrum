using UnityEngine;
using UnityEngine.InputSystem;
using LogitechG29.Sample.Input;
using G29 = LogitechG29.Runtime.LogitechG29;

[RequireComponent(typeof(Rigidbody))]
public class VanDrive : MonoBehaviour
{
    public InputControllerReader wheel;
    public bool autoDetectWheel = true, useClutch = true;
    public bool preferLogitechSdk = true;
    public bool useManualShifter;
    public bool useWheel;
    public float acceleration = 3.6f, maxSpeed = 90f / 3.6f, turning = 105f;
    public float braking = 16f, grip = 20f, reverseSpeed = 4f, steeringResponse = 6.5f;
    [Range(0, 0.2f)] public float pedalDeadzone = 0.03f;

    [Range(0f, 0.8f)] public float wheelSteeringSensitivity = 0.55f;
    [Range(0, 20)] public int maxDamageDamper = 9;

    Rigidbody rb;
    ForestRace race;
    G29 damperWheel;
    int currentDamper;
    float damperStrength;
    float gas, brake, steer, clutch;
    float driftBlend;
    [Header("Cabin animation")]
    [SerializeField] Transform cabinWheel, steeringAxisMarker, speedometerNeedle, speedometerAxisMarker;
    Vector3 cabinWheelAxis;
    Quaternion cabinWheelRest;
    float cabinWheelAngle;
    Vector3 speedometerAxis;
    Quaternion speedometerRest;
    Collider body;
    PhysicsMaterial roadMaterial;
    bool handbrake;
    bool wheelBrakeSlide;
    bool brakeHeld, reverseReady, pedalReverse;
    bool usingSdkAxes, sdkGasArmed, manualGearActive, shifterKeyHeld;
    int direction = 1, gear = 1;
    public bool UsingWheel { get; private set; }
    public float Clutch => clutch;
    public int SelectedGear => manualGearActive && direction > 0 ? gear : direction;
    public float Drift => driftBlend;
    public bool Handbraking => handbrake;
    public string Gear => direction == 0 ? "N" : direction < 0 ? "R" : manualGearActive ? gear.ToString() : "D";

    public bool WheelDetected { get; private set; }
    public float Gas => gas;
    public float Brake => brake;
    public float Steering => steer;
    public float Speed => Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up).magnitude;
    public string InputStatus => (UsingWheel ? (usingSdkAxes ? "G29 · SDK" : "G29 · HID")
        : WheelDetected ? "Клавиатура · G29 найден" : "Клавиатура · G29 не найден")
        + $" | газ {gas:F2} · тормоз {brake:F2} · сцепление {clutch:F2} · руль {steer:F2} · {Gear}";

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        race = GetComponent<ForestRace>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints |= RigidbodyConstraints.FreezeRotation;
        rb.linearDamping = 0;
        body = GetComponent<Collider>();
        roadMaterial = new PhysicsMaterial("Car grip") { staticFriction = 0, dynamicFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0 };
        body.material = roadMaterial;

        if (cabinWheel && steeringAxisMarker)
        {
            cabinWheelRest = cabinWheel.localRotation;
            cabinWheelAxis = steeringAxisMarker.localPosition.normalized;
        }
        if (speedometerNeedle && speedometerAxisMarker)
        {
            speedometerRest = speedometerNeedle.localRotation;
            speedometerAxis = speedometerAxisMarker.localPosition.normalized;
        }
    }

    float Pedal(float value) => Mathf.Clamp01((value - pedalDeadzone) / (1 - pedalDeadzone));

    void Update()
    {
        var device = InputSystem.GetDevice<G29>();
        bool hasHid = device != null && device.enabled;
        float sdkSteer = 0f, sdkGas = 0f, sdkBrake = 0f;
        float? sdkClutch = null;
        bool hasSdk = (autoDetectWheel || useWheel) && preferLogitechSdk
            && G29.TryReadSdkAxes(!hasHid, out sdkSteer, out sdkGas, out sdkBrake, out sdkClutch);
        WheelDetected = hasHid || hasSdk;
        // После подключения SDK газ включается только после отпускания педали.
        sdkGasArmed = hasSdk && (sdkGasArmed || sdkGas <= pedalDeadzone);
        var k = Keyboard.current;
        bool shifterKey = k != null && k.pKey.isPressed;
        if (shifterKey && !shifterKeyHeld) useManualShifter = !useManualShifter;
        shifterKeyHeld = shifterKey;
        float desired = k == null ? 0 : k.rKey.isPressed ? -1 : k.wKey.isPressed ? 1 : k.sKey.isPressed ? -1 : 0;
        float keyboardSteer = k == null ? 0f : (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
        bool keyboardClutch = k != null && k.leftShiftKey.isPressed;
        bool keyboardDriving = desired != 0 || keyboardSteer != 0 || keyboardClutch;
        UsingWheel = !keyboardDriving && WheelDetected && (autoDetectWheel || useWheel);
        manualGearActive = UsingWheel && useManualShifter && hasHid;
        bool raceLocked = race && (race.CountingDown || race.Ended || race.Paused);
        if (!UsingWheel || manualGearActive || raceLocked)
            brakeHeld = reverseReady = pedalReverse = false;
        float target;
        if (UsingWheel)
        {
            usingSdkAxes = hasSdk;
            gas = Pedal(usingSdkAxes ? (sdkGasArmed ? sdkGas : 0f) : device.Throttle.ReadValue());
            brake = Pedal(usingSdkAxes ? sdkBrake : device.Brake.ReadValue());
            target = ShapeWheelSteering(usingSdkAxes ? sdkSteer : device.Steering.ReadValue(), wheelSteeringSensitivity);
            gear = 1;
            clutch = useClutch ? Pedal(sdkClutch ?? (hasHid ? device.Clutch.ReadValue() : 0f)) : 0f;
            if (manualGearActive)
            {
                gear = device.Shifter7.isPressed ? -1 : device.Shifter1.isPressed ? 1 : device.Shifter2.isPressed ? 2
                    : device.Shifter3.isPressed ? 3 : device.Shifter4.isPressed ? 4 : device.Shifter5.isPressed ? 5
                    : device.Shifter6.isPressed ? 6 : 0;
            }
            if (!manualGearActive && !raceLocked)
                ReadAutomaticReverse();
            direction = pedalReverse || gear < 0 ? -1 : gear == 0 ? 0 : 1;
            if (Vector3.Dot(rb.linearVelocity, transform.forward) * direction < -0.5f) direction = 0;
        }
        else
        {
            usingSdkAxes = false;
            float speed = Vector3.Dot(rb.linearVelocity, transform.forward);
            gas = desired != 0 && speed * desired > -0.4f ? 1 : 0;
            brake = desired != 0 && gas == 0 ? 1 : 0;
            if (gas > 0) direction = (int)desired;
            target = keyboardSteer;
            clutch = useClutch && keyboardClutch ? 1 : 0;
        }
        float response = race ? race.Steering : 1f;
        float inputResponse = UsingWheel ? 1.3f : 1f;
        steer = Mathf.MoveTowards(steer, target, steeringResponse * response * inputResponse * Time.deltaTime);
        bool leftPaddle = UsingWheel && ((hasHid && device.LeftBumper.isPressed) || (hasSdk && G29.IsSdkLeftPaddlePressed()));
        handbrake = (k != null && k.spaceKey.isPressed)
            || (UsingWheel && wheel && wheel.Handbrake > 0.5f)
            || leftPaddle;
        UpdateWheelDamper();
    }

    static float ShapeWheelSteering(float input, float sensitivity)
    {
        float value = Mathf.Clamp(input, -1f, 1f);
        return value * (1f + Mathf.Clamp(sensitivity, 0f, 0.8f) * (1f - Mathf.Abs(value)));
    }

    static bool WheelBrakeSlide(bool active, float brake, float speed, float turn)
    {
        if (active) return brake > 0.12f && speed > 3.2f && turn > 0.09f;
        return brake > 0.23f && speed > 4.5f && turn > 0.15f;
    }

    void ReadAutomaticReverse()
    {
        bool pressed = brake > 0.12f;
        bool stopped = Speed <= 0.18f;
        if (gas > 0.05f)
            reverseReady = pedalReverse = false;
        else if (pressed && !brakeHeld)
        {
            pedalReverse = reverseReady && stopped;
            reverseReady = false;
        }
        else if (!pressed && brakeHeld)
        {
            reverseReady = stopped && !pedalReverse;
            pedalReverse = false;
        }

        brakeHeld = pressed;
        if (pedalReverse)
        {
            gas = brake;
            brake = 0f;
        }
    }

    int DamageDamper(int health)
    {
        return Mathf.RoundToInt(Mathf.Clamp(maxDamageDamper, 0, 20) * (1f - Mathf.Clamp01(health / 100f)));
    }

    void UpdateWheelDamper()
    {
        if (!race || race.Ended || !UsingWheel || !Application.isFocused || Time.timeScale == 0f)
        {
            StopWheelDamper();
            return;
        }

        int strength = DamageDamper(race.Health);
        var device = strength > 0 ? InputSystem.GetDevice<G29>() : null;
        if (damperWheel != null && device != damperWheel)
        {
            StopWheelDamper();
            if (damperWheel != null) return;
        }
        if (device == null) { damperStrength = 0f; return; }
        if (!device.added || !device.enabled || !device.IsConnected) { damperStrength = 0f; currentDamper = 0; return; }
        damperStrength = Mathf.MoveTowards(damperStrength, strength, 25f * Time.unscaledDeltaTime);
        int nextDamper = Mathf.RoundToInt(damperStrength);
        if (nextDamper == currentDamper || !device.PlayDamperForce(nextDamper)) return;
        damperWheel = device;
        currentDamper = nextDamper;
    }

    void StopWheelDamper()
    {
        damperStrength = 0f;
        if (damperWheel == null) return;
        if (damperWheel.StopDamperForce()) damperWheel = null;
        currentDamper = 0;
    }

    void OnApplicationFocus(bool focused) { if (!focused) StopWheelDamper(); }
    void OnApplicationPause(bool paused) { if (paused) StopWheelDamper(); }

#if UNITY_EDITOR
    void OnEnable() => UnityEditor.EditorApplication.pauseStateChanged += OnEditorPause;

    void OnEditorPause(UnityEditor.PauseState state)
    {
        if (state == UnityEditor.PauseState.Paused) StopWheelDamper();
    }
#endif

    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.pauseStateChanged -= OnEditorPause;
#endif
        StopWheelDamper();
    }

    void FixedUpdate()
    {
        rb.angularVelocity = Vector3.zero;
        if (race && race.CountingDown)
        {
            wheelBrakeSlide = false;
            rb.linearVelocity = Vector3.Project(rb.linearVelocity, Vector3.up);
            return;
        }
        if (race && race.Ended)
        {
            wheelBrakeSlide = false;
            Vector3 flat = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
            rb.linearVelocity += Vector3.MoveTowards(flat, Vector3.zero, braking * Time.fixedDeltaTime) - flat;
            return;
        }
        if (!Physics.Raycast(body.bounds.center, Vector3.down, body.bounds.extents.y + 0.25f, ~0, QueryTriggerInteraction.Ignore))
        {
            wheelBrakeSlide = false;
            return;
        }
        float dt = Time.fixedDeltaTime, speed = Vector3.Dot(rb.linearVelocity, transform.forward);
        bool offRoad = race && race.OffRoad;
        float turnAmount = Mathf.Abs(steer);
        wheelBrakeSlide = UsingWheel && !offRoad && WheelBrakeSlide(wheelBrakeSlide, brake, speed, turnAmount);
        bool drifting = handbrake && !offRoad && speed > 2.6f && turnAmount > (UsingWheel ? 0.14f : 0.2f)
            && (brake <= 0.05f || wheelBrakeSlide);
        float mudSlide = Mathf.InverseLerp(6f, maxSpeed * 0.8f, speed) * Mathf.InverseLerp(0.35f, 0.85f, turnAmount) * 0.42f;
        bool keyboardBrakeDrift = !UsingWheel && !offRoad && brake > 0.45f && speed > 5f && turnAmount > 0.28f;
        float targetSlide = drifting || wheelBrakeSlide ? 1f : keyboardBrakeDrift ? 0.82f : offRoad ? 0f : mudSlide;
        driftBlend = Mathf.MoveTowards(driftBlend, targetSlide, (targetSlide > driftBlend ? 7f : 1.25f) * dt);
        float limit = direction == 1 ? maxSpeed : reverseSpeed;
        float power = gas * (1 - clutch) * (direction == 0 || brake > 0.05f || handbrake ? 0 : 1);
        if (offRoad) { limit = Mathf.Min(limit, 5f); power *= 0.65f; }
        float traction = race ? race.Traction : 1f;
        float pull = direction > 0 ? Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(0f, maxSpeed, speed)) : 1f;
        float drive = Mathf.Min(power * acceleration * pull, Mathf.Max(0, (limit - speed * direction) / dt));
        rb.AddForce(transform.forward * drive * direction, ForceMode.Acceleration);
        Vector3 velocity = rb.linearVelocity;
        float sideSpeed = Vector3.Dot(velocity, transform.right);
        float slipRatio = Mathf.Abs(sideSpeed) / Mathf.Max(1f, Mathf.Abs(speed));
        // При сильном скольжении постепенно возвращаем сцепление, чтобы машина не развернулась.
        float slide = driftBlend * (1f - Mathf.InverseLerp(0.48f, 0.78f, slipRatio));
        float lateralGrip = grip * traction * Mathf.Lerp(offRoad ? 0.65f : 0.78f, 0.09f, slide);
        velocity -= transform.right * sideSpeed * Mathf.Clamp01(lateralGrip * dt);
        Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
        // При перекладке руля ручник возвращает полное усилие постепенно.
        float handbrakeStrength = drifting ? 0.06f : Mathf.Lerp(0.65f, 0.06f, driftBlend);
        float serviceBrake = brake;
        if (wheelBrakeSlide) serviceBrake *= Mathf.Lerp(0.74f, 0.29f, slide);
        else if (keyboardBrakeDrift) serviceBrake *= Mathf.Lerp(1f, 0.42f, slide);
        float brakeStrength = handbrake ? Mathf.Max(handbrakeStrength, serviceBrake) : serviceBrake;
        float stop = brakeStrength * braking + (power < 0.01f ? 0.9f : 0);
        if (offRoad && (power < 0.01f || Mathf.Abs(speed) > limit)) stop += 3f;
        rb.linearVelocity = velocity - horizontal + Vector3.MoveTowards(horizontal, Vector3.zero, stop * dt);
        float turn = steer * turning * Mathf.Clamp(speed / 2.2f, -1, 1) / (1 + Mathf.Abs(speed) * 0.068f);
        turn *= Mathf.Lerp(1f, 1.2f, slide);
        if (race) turn *= race.Steering;
        rb.MoveRotation(rb.rotation * Quaternion.Euler(0, turn * dt, 0));
    }
    void OnDestroy() { if (roadMaterial) Destroy(roadMaterial); }

    void LateUpdate()
    {
        if (cabinWheel && steeringAxisMarker)
        {
            float targetAngle = steer * (UsingWheel ? 450f : 120f);
            cabinWheelAngle = Mathf.MoveTowards(cabinWheelAngle, targetAngle, (UsingWheel ? 600f : 240f) * Time.deltaTime);
            cabinWheel.localRotation = cabinWheelRest * Quaternion.AngleAxis(cabinWheelAngle, cabinWheelAxis);
        }
        if (speedometerNeedle && speedometerAxisMarker)
            speedometerNeedle.localRotation = speedometerRest * Quaternion.AngleAxis(Mathf.Clamp01(Speed * 3.6f / 100f) * 250f, speedometerAxis);
    }
}
