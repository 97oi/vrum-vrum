using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

public sealed class PcVrStartup : MonoBehaviour
{
    XRManagerSettings manager;
    XRDisplaySubsystem display;
    bool manualStart;
    bool multiPass;
    bool initializing;
    bool ownsLoader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (HasArgument(args, "-no-vr"))
        {
            Debug.Log("PC VR: disabled by -no-vr.");
            return;
        }

        var settings = XRGeneralSettings.Instance;
        if (!settings || !settings.Manager) return;
        var startup = new GameObject("PC VR Startup").AddComponent<PcVrStartup>();
        startup.manager = settings.Manager;
        startup.manualStart = HasArgument(args, "-vr-manual");
        startup.multiPass = HasArgument(args, "-vr-multipass");
        DontDestroyOnLoad(startup.gameObject);
    }

    static bool HasArgument(string[] args, string name) =>
        Array.Exists(args, arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));

    void Start()
    {
        if (manualStart) Debug.Log("PC VR: manual mode. Start Quest Link and press F8 in the game window.");
        else StartCoroutine(StartVr());
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (!initializing && manager.activeLoader == null && keyboard != null && keyboard.f8Key.wasPressedThisFrame)
            StartCoroutine(StartVr());
    }

    IEnumerator StartVr()
    {
        initializing = true;
        yield return null;
        if (manager.activeLoader == null)
        {
            var settings = OpenXRSettings.Instance;
            if (multiPass && settings) settings.renderMode = OpenXRSettings.RenderMode.MultiPass;
            string stereo = settings ? settings.renderMode.ToString() : "unknown";
            Debug.Log($"PC VR: initializing OpenXR. Graphics API: {SystemInfo.graphicsDeviceType}, stereo: {stereo}.");
            yield return manager.InitializeLoader();
            if (manager.activeLoader == null)
                Debug.LogWarning("PC VR: OpenXR did not initialize. Start Link and press F8 to retry from the game window.");
            else
            {
                ownsLoader = true;
                display = manager.activeLoader.GetLoadedSubsystem<XRDisplaySubsystem>();
                if (display != null) display.displayFocusChanged += OnDisplayFocusChanged;
                Debug.Log("PC VR: starting OpenXR subsystems.");
                manager.StartSubsystems();
                Debug.Log($"PC VR: OpenXR runtime: {OpenXRRuntime.name}, display running: {display?.running == true}.");
            }
        }
        initializing = false;
    }

    static void OnDisplayFocusChanged(bool focused) => Debug.Log($"PC VR: display focus: {focused}.");

    void OnApplicationQuit() => Shutdown();
    void OnDestroy() => Shutdown();

    void Shutdown()
    {
        if (!ownsLoader) return;
        ownsLoader = false;
        if (display != null) display.displayFocusChanged -= OnDisplayFocusChanged;
        display = null;
        if (!manager || manager.activeLoader == null) return;

        Debug.Log("PC VR: stopping OpenXR before exit.");
        manager.DeinitializeLoader();
        Debug.Log("PC VR: OpenXR loader released.");
    }
}
