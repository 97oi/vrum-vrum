using Bhaptics.SDK2;
using UnityEngine;

public sealed class VestHapticsStartup : MonoBehaviour
{
    [SerializeField] GameObject sdkPrefab;
    void Awake()
    {
        if (!sdkPrefab || FindFirstObjectByType<BhapticsSDK2>()) return;
        var settings = BhapticsSettings.Instance;
        if (!settings || string.IsNullOrWhiteSpace(settings.AppId) || string.IsNullOrWhiteSpace(settings.ApiKey)) return;
        Instantiate(sdkPrefab);
    }
}
