using UnityEngine;
using UnityEngine.Rendering.Universal;

// Свет, который есть везде, даже в комнате без окон
public class InGameDaynightLightView : MonoBehaviour {
    [SerializeField]
    private Light2D _daynightLight;

    private Camera _camera;
    private Color _background;

    public void SetColor(Color color) {
        _daynightLight.color = color;
    }

    // За краем карты виден фон камеры. Свет на него не действует, и ночью он светился бы
    public void SetSkyColor(Color sky) {
        if (_camera == null) {
            _camera = Camera.main;
            if (_camera == null) {
                return;
            }

            _background = _camera.backgroundColor;
        }

        _camera.backgroundColor = _background * new Color(Mathf.Min(sky.r, 1f), Mathf.Min(sky.g, 1f), Mathf.Min(sky.b, 1f));
    }
}
