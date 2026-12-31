using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "PipesLensConfig", menuName = "Scriptable Objects/PipesLensConfig", order = 0)]
public class PipesLensConfig : LensConfig {
    [field: SerializeField]
    [field: Tooltip("Белые, красятся в цвет воды. Номер — сумма сторон, куда идёт труба: вверх 1, вправо 2, вниз 4, влево 8")]
    public List<Sprite> Pipes { get; private set; } = new();

    [field: SerializeField]
    [field: Tooltip("Прямая труба без крепления, вверх и вправо")]
    public Sprite PlainUp { get; private set; }

    [field: SerializeField]
    public Sprite PlainRight { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Кран у прибора, белый")]
    public Sprite Tap { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Водомер на вводе")]
    public Sprite Meter { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Водомер на трубе, которая идёт вверх")]
    public Sprite MeterVertical { get; private set; }

    [field: SerializeField]
    public Sprite Boiler { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Стояк на соседний этаж, стрелка вверх")]
    public Sprite Riser { get; private set; }

    [field: SerializeField]
    public Color Cold { get; private set; } = new(0.42f, 0.72f, 1f);

    [field: SerializeField]
    public Color Hot { get; private set; } = new(1f, 0.5f, 0.42f);

    [field: SerializeField]
    [field: Tooltip("Труба под улицей и ввод в дом")]
    public Color Street { get; private set; } = new(0.3f, 0.56f, 0.9f);

    [field: SerializeField]
    [field: Tooltip("Насколько темнеют трубы, краны и шланги, в которых нет воды")]
    public Color Dry { get; private set; } = new(0.42f, 0.44f, 0.5f);

    [field: SerializeField]
    [field: Tooltip("Во что красится перекрытый кран")]
    public Color Closed { get; private set; } = new(1f, 0.78f, 0.25f);
}
