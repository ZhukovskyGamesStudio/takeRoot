using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

[CreateAssetMenu(fileName = "CameraMovementConfig", menuName = "Scriptable Objects/CameraMovementConfig", order = 0)]
public class CameraMovementConfig : ScriptableObject {
    public bool IsEdgeMoving = true, IsDragMoving = true;

    public float CameraSpeed = 10f;

    public float EdgeMargin = 20f;

    public Rect CameraBounds;

    public float ZoomStep = 1.15f; // Zoom multiplier per one wheel notch

    public float ZoomSharpness = 14f; // How fast camera reaches target zoom

    public float MinZoom = 5f; // Minimum zoom level

    public float MaxZoom = 20f; // Maximum zoom level

    [Tooltip("С какого отдаления дома снова закрываются стенами и крышами и с какого приближения открываются")]
    public float FarZoom = 14f, NearZoom = 12f;

    [field: SerializeField]
    [field: Tooltip("Чем рисуется первый этаж, когда смотрят на второй")]
    public Material LowerStoreyMaterial { get; private set; }

    public MouseButton MouseButtonToUse = MouseButton.Middle;
}