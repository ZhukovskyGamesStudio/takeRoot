using UnityEngine;

[CreateAssetMenu(fileName = "LightingConfig", menuName = "Scriptable Objects/LightingConfig", order = 0)]
public class LightingConfig : ScriptableObject {
    [field: SerializeField]
    [field: Tooltip("Доля уличного света, которая остаётся в доме без окон и ламп")]
    public Color IndoorShare { get; private set; } = new(0.5f, 0.5f, 0.57f);

    [field: SerializeField]
    [field: Tooltip("Темнее не бывает даже ночью в комнате без окон: игроку нужно видеть поселенцев")]
    public Color Darkest { get; private set; } = new(0.23f, 0.26f, 0.38f);

    [field: SerializeField]
    [field: Tooltip("Подвал без ламп в любое время суток: темно, но видно, что где стоит")]
    public Color Basement { get; private set; } = new(0.3f, 0.3f, 0.33f);

    [field: Header("Свет из окон и дверей"), SerializeField]
    [field: Min(1)]
    public int OpeningRadius { get; private set; } = 12;

    [field: SerializeField]
    [field: Tooltip("Яркость у самого проёма от одной его клетки")]
    public float OpeningStrength { get; private set; } = 0.5f;

    [field: SerializeField]
    [field: Min(1)]
    [field: Tooltip("Во сколько раз открытая дверь ярче окна")]
    public float DoorwayBonus { get; private set; } = 1.6f;

    [field: SerializeField]
    [field: Tooltip("На таком расстоянии в клетках свет слабеет вдвое")]
    public float OpeningHalfDistance { get; private set; } = 4.5f;

    [field: SerializeField]
    [field: Range(0f, 1f)]
    [field: Tooltip("Сколько света расходится по комнате, отражаясь от стен")]
    public float Bounce { get; private set; } = 1f;

    [field: Header("Лампы"), SerializeField]
    [field: Range(0f, 1f)]
    [field: Tooltip("Насколько дневной свет забивает лампу")]
    public float LampFadeInDaylight { get; private set; } = 0.85f;

    [field: SerializeField]
    [field: Tooltip("Насколько ярко окно с улицы показывает свет в комнате")]
    public float WindowGlow { get; private set; } = 1.3f;

    [field: SerializeField]
    [field: Tooltip("При такой яркости неба (x) окна светятся в полную силу, а при такой (y) уже не видно, что внутри горит свет")]
    public Vector2 WindowGlowSky { get; private set; } = new(0.65f, 0.95f);
}
