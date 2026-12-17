using UnityEngine;


public class DriveTestView : MonoBehaviour
{
    public VanDrive car;
    public Camera vrCamera;

    CarTelemetryHandler telemetry;
    int collisions;
    float lastImpact;

    void Start()
    {
        telemetry = car.GetComponent<CarTelemetryHandler>();
        if (!vrCamera) vrCamera = Camera.main;
        if (!vrCamera) return;
        vrCamera.enabled = true;
        var listener = vrCamera.GetComponent<AudioListener>();
        if (listener) listener.enabled = true;
    }

    void OnCollisionEnter(Collision hit)
    {
        if (!hit.gameObject.name.StartsWith("Obstacle")) return;
        collisions++;
        lastImpact = hit.relativeVelocity.magnitude;
    }

    public bool showPanel = true;

    void OnGUI()
    {
        if (!Application.isEditor || !showPanel) return;
        if (!car) return;
        GUILayout.BeginArea(new Rect(20, 185, 330, 230));
        GUILayout.Label(car.UsingWheel ? "G29" : "клавиатура");
        GUILayout.Label($"гз {car.Gas:F2} | тормозИШАК {car.Brake:F2} | рул {car.Steering:F2}");
        GUILayout.Label($"с {car.Speed * 3.6f:F1} км/ч | прдч {car.Gear} | сцеп {car.Clutch:F2}");
        GUILayout.Label($"толк: {collisions}, посл: {lastImpact:F1} м/с");
        GUILayout.Label($"наклон вперёд {telemetry.Pitch:F1}°, боковой {telemetry.Roll:F1}°");
        GUILayout.EndArea();
    }


}
