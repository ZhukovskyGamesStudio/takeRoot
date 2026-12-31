using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WiresLensConfig", menuName = "Scriptable Objects/WiresLensConfig", order = 0)]
public class WiresLensConfig : LensConfig {
    [field: SerializeField]
    [field: Tooltip("Номер — сумма сторон, куда идёт провод: вверх 1, вправо 2, вниз 4, влево 8")]
    public List<Sprite> Wires { get; private set; } = new();

    [field: SerializeField]
    public Sprite Panel { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Вводной щит дома и щит на лестничной площадке")]
    public Sprite MainBoard { get; private set; }

    [field: SerializeField]
    public Sprite FloorBoard { get; private set; }

    [field: SerializeField]
    public Sprite Meter { get; private set; }

    [field: SerializeField]
    public Sprite Socket { get; private set; }

    [field: SerializeField]
    public Sprite BigSocket { get; private set; }

    [field: SerializeField]
    public Sprite Lamp { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Прямой кабель без скобы, вверх и вправо")]
    public Sprite PlainUp { get; private set; }

    [field: SerializeField]
    public Sprite PlainRight { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Конец спуска за розеткой")]
    public Sprite Plug { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Распаечная коробка")]
    public Sprite Box { get; private set; }

    // Для пучка кабелей: обычная накрыла бы соседние
    [field: SerializeField]
    public Sprite SmallBox { get; private set; }

    [field: SerializeField]
    public Sprite Joint { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Стояк на соседний этаж")]
    public Sprite Riser { get; private set; }

    [field: SerializeField]
    public Color StreetWire { get; private set; } = new(0.95f, 0.78f, 0.3f);

    [field: SerializeField]
    public Color DeviceCord { get; private set; } = new(0.75f, 0.8f, 0.88f);

    [field: SerializeField]
    [field: Tooltip("Во что красится всё, до чего не доходит ток")]
    public Color Dead { get; private set; } = new(0.38f, 0.42f, 0.52f);

    [field: SerializeField]
    [field: Tooltip("У шнура нет обводки, поэтому он светлее остального")]
    public Color DeadCord { get; private set; } = new(0.49f, 0.54f, 0.65f);
}
