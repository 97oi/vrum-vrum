using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Заранее создаём кубики или ящики и включаем их по мере надобности.
internal sealed class RaceObjectPool
{
    sealed class Slot
    {
        public GameObject item;
        public int type, order;
        public float expiresAt;
    }

    readonly List<Slot> slots = new List<Slot>();
    readonly GameObject root;
    readonly int limit;
    int nextOrder;

    public RaceObjectPool(Scene scene, string name, GameObject[] prefabs, int capacity, float size = 0f,
        System.Action<GameObject, int> prepare = null)
    {
        limit = Mathf.Max(1, capacity);
        root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.SetActive(false);

        for (int type = 0; type < prefabs.Length; type++)
        {
            if (!prefabs[type]) continue;
            for (int i = 0; i < limit; i++)
            {
                GameObject item = Object.Instantiate(prefabs[type], root.transform);
                if (size > 0f) item.transform.localScale = Vector3.one * size;
                item.SetActive(false);
                prepare?.Invoke(item, i);
                slots.Add(new Slot { item = item, type = type, order = i - limit });
            }
        }
        root.SetActive(true);
    }

    public int ActiveCount
    {
        get
        {
            int count = 0;
            foreach (Slot slot in slots) if (slot.item.activeSelf) count++;
            return count;
        }
    }

    public void ReleaseExpired(float now, System.Func<Vector3, bool, bool> shouldRelease = null)
    {
        foreach (Slot slot in slots)
        {
            if (!slot.item.activeSelf) continue;
            bool expired = now >= slot.expiresAt;
            if (shouldRelease == null ? expired : shouldRelease(slot.item.transform.position, expired))
                slot.item.SetActive(false);
        }
    }

    public bool HasNearby(Vector3 point, float distance)
    {
        float squared = distance * distance;
        foreach (Slot slot in slots)
            if (slot.item.activeSelf && (slot.item.transform.position - point).sqrMagnitude < squared) return true;
        return false;
    }

    public bool Spawn(int type, Vector3 position, float now, float lifetime) =>
        Spawn(type, position, now, lifetime, out _);

    public bool Spawn(int type, Vector3 position, float now, float lifetime, out GameObject item)
    {
        item = null;
        Slot free = null, oldest = null;
        int active = 0;
        foreach (Slot slot in slots)
        {
            if (slot.item.activeSelf)
            {
                active++;
                if (oldest == null || slot.order < oldest.order) oldest = slot;
            }
            else if (slot.type == type && (free == null || slot.order < free.order)) free = slot;
        }

        if (active >= limit)
        {
            oldest.item.SetActive(false);
            if (free == null && oldest.type == type) free = oldest;
        }
        if (free == null) return false;

        free.item.transform.SetPositionAndRotation(position, Quaternion.identity);
        free.order = nextOrder++;
        free.expiresAt = now + lifetime;
        free.item.SetActive(true);
        item = free.item;
        return true;
    }

    public void Dispose() { if (root) Object.Destroy(root); }
}
