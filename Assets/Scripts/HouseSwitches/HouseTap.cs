using UnityEngine;

// Прибор, к которому подведена вода: в его окне виден кран
public class HouseTap : MonoBehaviour {
    public WaterValve Valve { get; private set; }

    public void Init(WaterValve valve) {
        Valve = valve;
    }
}
