using System;
using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Городские сети во всех линзах, а ещё отопление, стоки, газ и связь в домах
[CreateAssetMenu(fileName = "NetworksLensConfig", menuName = "Scriptable Objects/NetworksLensConfig", order = 0)]
public class NetworksLensConfig : LensConfig {
    [field: SerializeField]
    public AYellowpaper.SerializedCollections.SerializedDictionary<NetworkKind, NetworkStyle> Styles { get; private set; } = new();

    [field: SerializeField]
    [field: Tooltip("Обратка отопления: идёт рядом с подачей")]
    public Color HeatReturn { get; private set; } = new(0.4f, 0.62f, 1f);

    [field: SerializeField]
    [field: Tooltip("Витая пара в квартирах: тоньше оптики и другого тона")]
    public NetworkStyle Pair { get; private set; } = new();

    [field: SerializeField]
    [field: Tooltip("Всё, до чего сеть не доходит")]
    public Color Dead { get; private set; } = new(0.42f, 0.44f, 0.5f);

    [field: SerializeField]
    [field: Tooltip("Узлы на улице: колодцы, камеры, будки")]
    public AYellowpaper.SerializedCollections.SerializedDictionary<NetworkNodeType, Sprite> StreetIcons { get; private set; } = new();

    [field: SerializeField]
    [field: Tooltip("Узлы в домах: батареи, плиты, розетки")]
    public AYellowpaper.SerializedCollections.SerializedDictionary<HouseNodeType, Sprite> HouseIcons { get; private set; } = new();

    [field: SerializeField]
    [field: Tooltip("Щит в трансформаторной будке, от него расходятся линии к домам")]
    public Sprite Board { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Стоит вместо узла, который перекрыли")]
    public Sprite Closed { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Стояк на соседний этаж, белая стрелка вверх")]
    public Sprite Riser { get; private set; }
}

// Как рисовать одну сеть
[Serializable]
public class NetworkStyle {
    [field: SerializeField]
    public Color Color { get; private set; } = Color.white;

    [field: SerializeField]
    [field: Tooltip("Сдвиг от середины клетки, чтобы соседние сети не лежали друг на друге")]
    public Vector2 Shift { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Линии в домах, белые. Номер — сумма сторон: вверх 1, вправо 2, вниз 4, влево 8. Пусто, если эта сеть видна только на улице")]
    public List<Sprite> Lines { get; private set; } = new();

    [field: SerializeField]
    [field: Tooltip("Прямые куски без креплений, вверх и вправо")]
    public Sprite PlainUp { get; private set; }

    [field: SerializeField]
    public Sprite PlainRight { get; private set; }
}
