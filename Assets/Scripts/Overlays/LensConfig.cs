using UnityEngine;

// Общее для всех линз
public abstract class LensConfig : ScriptableObject {
    [field: SerializeField]
    [field: Tooltip("Не зависит от света")]
    public Material Material { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Затемнение всего, кроме проводов или труб")]
    public Color Dimming { get; private set; } = new(0.04f, 0.07f, 0.13f, 0.5f);

    [field: SerializeField]
    [field: Tooltip("Силуэт срезанной стены: сама стена и её верх")]
    public Color Wall { get; private set; } = new(0.4f, 0.55f, 0.8f, 0.16f);

    [field: SerializeField]
    public Color WallTop { get; private set; } = new(0.5f, 0.65f, 0.9f, 0.34f);
}
