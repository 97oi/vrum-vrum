using UnityEngine;

public class Spavn : MonoBehaviour
{
    public Figurka[] templates;
    public Collider ground; // В Inspector указываем коллайдер дороги.
    public Transform car;
    public float interval = 3f, radius = 12f, lifetime = 30f;
    public int maxIngredients = 15;
    [Min(0f)] public float crossingSpeed = 1.7f;
    [SerializeField] GameObject[] bonusModels = System.Array.Empty<GameObject>();
    [SerializeField] GameObject[] penaltyModels = System.Array.Empty<GameObject>();

    const float CubeSize = 0.3f;
    RaceObjectPool cubes;
    public int ActiveCount => cubes == null ? 0 : cubes.ActiveCount;
    Ochki game;
    ForestRace race;
    int next, speedGroup;
    float nextSpawn;
    Rigidbody body;
    Camera view;
    Vector3[] circuit, roadHalfWidths;
    (Vector3 point, Vector3 halfWidth)[] candidates;
    internal Vector3[] Circuit => circuit;

    void Start()
    {
        if (!ground || !car) return;
        ReadCircuit();
        if (templates == null || templates.Length == 0) return;
        game = FindFirstObjectByType<Ochki>();
        var prefabs = new GameObject[templates.Length];
        for (int i = 0; i < templates.Length; i++)
            if (templates[i]) prefabs[i] = templates[i].gameObject;
        cubes = new RaceObjectPool(gameObject.scene, "Spawned ingredients", prefabs, maxIngredients, CubeSize, PrepareModel);
        body = car.GetComponentInParent<Rigidbody>();
        if (body) race = body.GetComponent<ForestRace>();
        view = Camera.main;
        // Заполняем первые участки до показа кадра и стартового отсчёта.
        float distance = Random.Range(9f, 15f);
        for (int i = 0; i < 7 && cubes.ActiveCount < Mathf.Min(5, maxIngredients); i++)
        {
            if (TryAheadPosition(0f, out Vector3 position, out Vector3 offset, distance))
                SpawnAt(position, offset);
            distance += Random.Range(7f, 15f);
        }
        nextSpawn = Time.time + interval;
    }

    void PrepareModel(GameObject item, int index)
    {
        var target = item.GetComponent<Figurka>();
        var models = target.kind == IngredientKind.Positive ? bonusModels : penaltyModels;
        if (models.Length > 0 && models[index % models.Length])
            target.UseModel(models[index % models.Length]);
    }

    void Update()
    {
        if (cubes == null || Time.time < nextSpawn || (game && game.finished)
            || (race && (race.CountingDown || race.Ended))) return;
        if (!view || !view.isActiveAndEnabled) view = Camera.main;
        cubes.ReleaseExpired(Time.time, CanRecycle);

        float speed = body ? Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude : 0f;
        float delay = Mathf.Clamp(Mathf.Min(interval, 11f / Mathf.Max(1f, speed)), 0.2f, 10f);
        nextSpawn = Time.time + (Spawn(speed) ? delay * Random.Range(0.72f, 1.30f) : 0.18f);
    }

    bool Spawn(float speed)
    {
        if (cubes.ActiveCount >= Mathf.Max(1, maxIngredients)) return false;
        return TryAheadPosition(speed, out Vector3 position, out Vector3 offset) && SpawnAt(position, offset);
    }

    bool SpawnAt(Vector3 position, Vector3 offset)
    {
        if (!templates[next] || !cubes.Spawn(next, position, Time.time, lifetime, out GameObject item)) return false;
        float speed = crossingSpeed * (0.78f + 0.22f * speedGroup + Random.Range(-0.06f, 0.06f));
        item.GetComponent<Figurka>().MoveAcrossRoad(offset, speed, Random.Range(0.06f, 1.94f));
        speedGroup = (speedGroup + 1) % 3;
        next = (next + 1) % templates.Length;
        return true;
    }

    void ReadCircuit()
    {
        // У Forest Circuit каждая пара вершин — левый и правый край дороги.
        var road = ground as MeshCollider;
        if (!road || !road.sharedMesh || road.sharedMesh.name != "Forest Circuit") return;
        Vector3[] edges = road.sharedMesh.vertices;
        circuit = new Vector3[edges.Length / 2];
        roadHalfWidths = new Vector3[circuit.Length];
        candidates = new (Vector3, Vector3)[circuit.Length];
        for (int i = 0; i < circuit.Length; i++)
        {
            circuit[i] = road.transform.TransformPoint((edges[2 * i] + edges[2 * i + 1]) / 2f);
            roadHalfWidths[i] = road.transform.TransformVector((edges[2 * i + 1] - edges[2 * i]) / 2f);
        }
    }

    bool TryAheadPosition(float speed, out Vector3 position, out Vector3 offset, float seedDistance = 0f)
    {
        Vector3 forward = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
        bool hiddenOnly = seedDistance <= 0f;
        float fogEnd = FogHideDepth();
        float visibleRange = float.IsInfinity(fogEnd) ? 58f : Mathf.Clamp(fogEnd + 18f, 35f, 100f);
        float lookAhead = hiddenOnly ? Mathf.Max(radius, visibleRange, speed * 3.2f) + Random.Range(-6f, 12f) : seedDistance;
        float minimum = hiddenOnly ? Mathf.Max(12f, speed * 1.25f) : Mathf.Max(4f, seedDistance - 6f);
        float spacing = Random.Range(5.5f, 9.5f);
        if (circuit != null && circuit.Length > 2)
            return TryCircuitPosition(forward, lookAhead, minimum, hiddenOnly, spacing, out position, out offset);

        // Для других сцен, где нет линии трассы, ищем прямо перед машиной.
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        for (int i = 0; i < 24; i++)
        {
            Vector3 point = car.position + forward * Random.Range(minimum, lookAhead)
                + right * Random.Range(-2f, 2f);
            if (TryIngredientPosition(point, right * 2.7f, hiddenOnly, spacing, out position, out offset)) return true;
        }
        position = Vector3.zero;
        offset = Vector3.zero;
        return false;
    }

    public bool IsOnRoad(Vector3 point) => ground && HitRoad(point, out _);

    bool TryCircuitPosition(Vector3 forward, float lookAhead, float minimum, bool hiddenOnly, float spacing,
        out Vector3 position, out Vector3 offset)
    {
        offset = Vector3.zero;
        int index = 0;
        for (int i = 1; i < circuit.Length; i++)
            if ((circuit[i] - car.position).sqrMagnitude < (circuit[index] - car.position).sqrMagnitude)
                index = i;

        Vector3 roadDirection = circuit[NextIndex(index, 1)] - circuit[NextIndex(index, -1)];
        int step = Vector3.Dot(forward, roadDirection) >= 0f ? 1 : -1;
        float traveled = 0f;
        int count = 0;

        // Сохраняем кандидатные точки в массив, созданный при старте.
        for (int i = 0; i < circuit.Length && traveled < lookAhead; i++)
        {
            int following = NextIndex(index, step);
            float length = Vector3.Distance(circuit[index], circuit[following]);
            if (length > 0f && traveled + length >= minimum)
            {
                float fraction = Mathf.Min(1f, (lookAhead - traveled) / length);
                Vector3 point = Vector3.Lerp(circuit[index], circuit[following], fraction);
                candidates[count++] = (point,
                    Vector3.Lerp(roadHalfWidths[index], roadHalfWidths[following], fraction));
            }
            traveled += length;
            index = following;
        }
        // Проверяем дальние точки первыми и прекращаем поиск, как только нашли место.
        for (int i = count - 1; i >= 0; i--)
        {
            var candidate = candidates[i];
            if (TryIngredientPosition(candidate.point, candidate.halfWidth, hiddenOnly, spacing, out position, out offset)) return true;
        }
        position = Vector3.zero;
        return false;
    }

    int NextIndex(int index, int step) => (index + step + circuit.Length) % circuit.Length;

    bool TryIngredientPosition(Vector3 point, Vector3 halfWidth, bool hiddenOnly, float spacing, out Vector3 position, out Vector3 offset)
    {
        position = offset = Vector3.zero;
        if (cubes.HasNearby(point, spacing) || (hiddenOnly && InPlayerView(point + Vector3.up * 0.18f))) return false;
        if (!TryRoadPosition(point, out position) || !TryCrossing(position, halfWidth, out offset)) return false;
        if (hiddenOnly)
            for (int i = -2; i <= 2; i++)
                if (InPlayerView(position + offset * (i * 0.5f))) return false;
        return true;
    }

    bool CanRecycle(Vector3 point, bool expired)
    {
        Vector3 relative = point - car.position;
        bool passed = Vector3.Dot(relative, car.forward) < -15f && relative.sqrMagnitude > 19f * 19f;
        return (expired || passed) && !InPlayerView(point);
    }

    bool InPlayerView(Vector3 point)
    {
        if (!view) return true;
        return PointInPlayerView(point + Vector3.up * 0.15f) || PointInPlayerView(point + Vector3.up * 0.9f);
    }

    bool PointInPlayerView(Vector3 point)
    {
        Vector3 screen = view.WorldToViewportPoint(point);
        if (screen.z <= 0f || screen.z >= Mathf.Min(view.farClipPlane, FogHideDepth())) return false;
        // Запас по краям учитывает объём кубика и различия ракурса левого и правого глаза.
        if (screen.x < -0.15f || screen.x > 1.15f || screen.y < -0.15f || screen.y > 1.15f) return false;
        return !Physics.Linecast(view.transform.position, point, ~0, QueryTriggerInteraction.Ignore);
    }

    static float FogHideDepth()
    {
        if (!RenderSettings.fog) return float.PositiveInfinity;
        if (RenderSettings.fogMode == FogMode.Linear) return RenderSettings.fogEndDistance;
        float density = RenderSettings.fogDensity;
        if (density <= 0f) return float.PositiveInfinity;
        return (RenderSettings.fogMode == FogMode.Exponential ? 4.2f : 2.05f) / density;
    }

    bool TryCrossing(Vector3 center, Vector3 halfWidth, out Vector3 offset)
    {
        offset = Vector3.zero;
        if (crossingSpeed <= 0f) return true;
        halfWidth.y = 0f;
        float width = halfWidth.magnitude - 0.48f;
        if (width < 0.65f) return false;
        Vector3 across = halfWidth.normalized;
        Vector3 along = Vector3.Cross(across, Vector3.up);
        float reach = Mathf.Lerp(0.65f, width, Random.Range(0.45f, 1f));
        Vector3 route = across * reach + along * Random.Range(-1.6f, 1.6f);
        for (float scale = 1f; reach * scale >= 0.65f; scale *= 0.7f)
        {
            Vector3 step = route * (scale / 4f);
            bool clear = true;
            for (int i = -4; i <= 4; i++)
            {
                if (i == 0) continue;
                if (TryRoadPosition(center + step * i, out Vector3 point)
                    && Mathf.Abs(point.y - center.y) <= 0.06f) continue;
                clear = false;
                break;
            }
            if (!clear) continue;
            offset = step * 4f;
            return true;
        }
        return false;
    }

    bool TryRoadPosition(Vector3 point, out Vector3 position)
    {
        position = Vector3.zero;
        if (!HitRoad(point, out RaycastHit middle)) return false;
        // Проверяем углы кубика, чтобы он целиком стоял на дороге.
        float edge = CubeSize / 2f + 0.06f;
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                if (!HitRoad(point + new Vector3(x * edge, 0, z * edge), out RaycastHit corner) || Mathf.Abs(corner.point.y - middle.point.y) > 0.12f) return false;
        position = middle.point + Vector3.up * (CubeSize / 2f + 0.03f);
        return !Physics.CheckBox(position, Vector3.one * (CubeSize / 2f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
    }

    bool HitRoad(Vector3 point, out RaycastHit hit)
    {
        Bounds bounds = ground.bounds;
        point.y = bounds.max.y + 1f;
        return ground.Raycast(new Ray(point, Vector3.down), out hit, bounds.size.y + 2f);
    }

    void OnDestroy()
    {
        cubes?.Dispose();
    }
}
