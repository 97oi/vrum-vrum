using UnityEngine;

// Unity хранит тип числом: прежний штрафной кубик уже сохранён как 3.
public enum IngredientKind { Positive = 0, Negative = 3 }

[RequireComponent(typeof(Collider))]
public class Figurka : MonoBehaviour
{
    public IngredientKind kind;
    bool collected;
    Rigidbody movementBody;
    GameObject appearance;
    Animation walkAnimation;
    Vector3 roadCenter, roadOffset;
    float phase, phaseSpeed;
    bool facingAcross;

    void Awake() => GetComponent<Collider>().isTrigger = true;
    void OnEnable()
    {
        collected = false;
        phaseSpeed = 0f;
        if (walkAnimation && walkAnimation.GetClip("idle")) walkAnimation.Play("idle");
    }

    internal void UseModel(GameObject prefab)
    {
        appearance = Instantiate(prefab, transform, false);
        var renderers = appearance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) { Destroy(appearance); return; }
        Bounds bounds = new Bounds(transform.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
        foreach (var renderer in renderers)
        {
            Bounds part = renderer.localBounds;
            Matrix4x4 toIngredient = transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        bounds.Encapsulate(toIngredient.MultiplyPoint3x4(part.center + Vector3.Scale(part.extents, new Vector3(x, y, z))));
        }

        float cubeScale = transform.localScale.x;
        float modelScale = kind == IngredientKind.Positive && bounds.size.y > 0f
            ? 1.05f / bounds.size.y
            : Mathf.Min(1f, 0.66f / Mathf.Max(bounds.size.x, bounds.size.z), 0.82f / bounds.size.y);
        float scale = modelScale / cubeScale;
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        appearance.transform.localPosition = (appearance.transform.localPosition - feet) * scale - Vector3.up * 0.5f;
        appearance.transform.localScale *= scale;
        if (TryGetComponent(out Renderer cubeRenderer)) cubeRenderer.enabled = false;
        if (TryGetComponent(out BoxCollider box))
        {
            box.size = Vector3.Max(Vector3.one, bounds.size * scale);
            box.center = Vector3.up * (box.size.y * 0.5f - 0.5f);
        }
        walkAnimation = appearance.GetComponentInChildren<Animation>(true);
        if (walkAnimation) walkAnimation.playAutomatically = false;
    }

    internal void MoveAcrossRoad(Vector3 offset, float speed, float startPhase)
    {
        if (speed <= 0f || offset.sqrMagnitude < 0.01f) return;
        if (!movementBody)
        {
            movementBody = GetComponent<Rigidbody>();
            if (!movementBody) movementBody = gameObject.AddComponent<Rigidbody>();
            movementBody.isKinematic = true;
            movementBody.useGravity = false;
            movementBody.interpolation = RigidbodyInterpolation.Interpolate;
        }
        roadCenter = transform.position;
        roadOffset = offset;
        phaseSpeed = speed / (2f * offset.magnitude);
        phase = startPhase;
        facingAcross = phase < 1f;
        movementBody.position = transform.position = CrossingPosition();
        if (appearance) movementBody.rotation = AcrossRotation();
        if (walkAnimation && walkAnimation["walk"] != null)
        {
            walkAnimation["walk"].speed = Mathf.Clamp(speed / 1.6f, 0.65f, 1.5f);
            walkAnimation.Play("walk");
        }
    }

    void FixedUpdate()
    {
        if (phaseSpeed <= 0f) return;
        phase = Mathf.Repeat(phase + phaseSpeed * Time.fixedDeltaTime, 2f);
        movementBody.MovePosition(CrossingPosition());
        if (appearance && facingAcross != (phase < 1f))
        {
            facingAcross = phase < 1f;
            movementBody.MoveRotation(AcrossRotation());
        }
    }

    Quaternion AcrossRotation() => Quaternion.LookRotation(facingAcross ? roadOffset : -roadOffset);
    Vector3 CrossingPosition() => roadCenter + roadOffset * (Mathf.PingPong(phase, 1f) * 2f - 1f);

    void OnTriggerEnter(Collider other) => TryCollect(other);
    void OnTriggerStay(Collider other) => TryCollect(other);

    void TryCollect(Collider other)
    {
        if (collected) return;
        VanDrive car = other.GetComponentInParent<VanDrive>();
        if (car == null || car.Speed <= 0.18f) return;
        Ochki game = FindFirstObjectByType<Ochki>();
        if (game == null || game.finished) return;
        collected = true;
        CarTelemetryHandler telemetry = car.GetComponent<CarTelemetryHandler>();
        if (telemetry != null)
        {
            float side = Mathf.Clamp(car.transform.InverseTransformPoint(transform.position).x, -1f, 1f);
            telemetry.AddImpact(1.6f, -1.2f * side);
        }
        if (car.TryGetComponent(out VestHaptics vest)) vest.HitTarget();
        game.Collect(kind);
        gameObject.SetActive(false);
    }

}
