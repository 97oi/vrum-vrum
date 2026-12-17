using UnityEngine;

internal sealed class LapProgress
{
    internal const int GateCount = 40;
    readonly Vector3[] circuit;
    readonly int start, direction;
    readonly float halfWidth;
    Vector3 previous;

    public int Passed { get; private set; }
    public int Total => GateCount;

    public LapProgress(Vector3[] circuit, Vector3 position, Vector3 forward, float halfWidth)
    {
        this.circuit = circuit;
        this.halfWidth = halfWidth;
        previous = position;
        Vector3 startLine = position + forward * 2.5f;
        for (int i = 1; i < circuit.Length; i++)
            if ((circuit[i] - startLine).sqrMagnitude < (circuit[start] - startLine).sqrMagnitude) start = i;
        direction = Vector3.Dot(Tangent(start), forward) >= 0 ? 1 : -1;
    }

    int Wrap(int i) => (i + circuit.Length) % circuit.Length;

    Vector3 Tangent(int i) => Vector3.ProjectOnPlane(circuit[Wrap(i + 1)] - circuit[Wrap(i - 1)], Vector3.up).normalized;

    public bool Advance(Vector3 position)
    {
        if (Passed == GateCount) return true;
        int next = Wrap(start + direction * ((Passed + 1) * circuit.Length / GateCount));
        Vector3 gate = circuit[next];
        Vector3 forward = Tangent(next) * direction;
        float before = Vector3.Dot(previous - gate, forward);
        float after = Vector3.Dot(position - gate, forward);
        if (before < 0 && after >= 0)
        {
            Vector3 cross = Vector3.Lerp(previous, position, -before / (after - before)) - gate;
            if (Mathf.Abs(cross.y) < 1.5f && Mathf.Abs(Vector3.Dot(cross, Vector3.Cross(Vector3.up, forward))) <= halfWidth)
                Passed++;
        }
        previous = position;
        return Passed == GateCount;
    }
}
