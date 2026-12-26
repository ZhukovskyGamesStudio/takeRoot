using UnityEngine;
using UnityEngine.Rendering.Universal;

// Свет, который есть везде, даже в комнате без окон
public class InGameDaynightLightView : MonoBehaviour {
    [SerializeField]
    private Light2D _daynightLight;

    public void SetColor(Color color) {
        _daynightLight.color = color;
    }
}
