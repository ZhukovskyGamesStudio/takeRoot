using System.Collections.Generic;
using UnityEngine;

// То, что видно на стене: окно, наличник двери, картина. Когда стену срезает, окна и двери остаются полупрозрачными
public class WallDecor : MonoBehaviour {
    [SerializeField]
    private int _width;

    [field: SerializeField]
    [field: Tooltip("Пропускает свет")]
    public bool IsWindow { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Пропадает вместе со срезанной стеной: иначе картины и шкафчики лежат поверх соседней комнаты")]
    public bool IsHiddenWithWall { get; private set; }

    [field: SerializeField]
    [field: Tooltip("У самого пола: видно и на срезанной стене")]
    public bool IsLow { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Светящиеся стёкла окна, если их видно с улицы")]
    public SpriteRenderer Glow { get; private set; }

    // Меняется, когда окно появилось: по нему свет узнаёт, что пора пересчитать окна
    public static int WindowsVersion { get; private set; }

    // Появившиеся с прошлого раза: перебирать ради них всю сцену слишком долго
    public static List<WallDecor> Appeared { get; } = new();

    // Провод, который приходит к предмету с улицы: над срезанным домом он просвечивает вместе с ним
    public Mesh Line { get; set; }

    // Стоит не у стены: просвечивает, только пока в этих клетках кто-то есть
    public RectInt? CellsBehind { get; set; }

    // Для того, что собирают в коде: сколько клеток стены закрывает и чем рисуется
    public void Init(int width, Mesh line, bool isHiddenWithWall = false) {
        _width = width;
        IsHiddenWithWall = isHiddenWithWall;
        Line = line;
    }

    private void OnEnable() {
        Appeared.Add(this);
        if (IsWindow) {
            ActiveObjects<WallDecor>.Add(this);
            WindowsVersion++;
        }
    }

    private void OnDisable() {
        if (IsWindow) {
            ActiveObjects<WallDecor>.Remove(this);
        }
    }

    public IEnumerable<Vector2Int> GetWallCells() {
        Vector2Int left = Vector2Int.RoundToInt(transform.position);
        for (int x = 0; x < _width; x++) {
            yield return left + Vector2Int.right * x;
        }
    }
}
