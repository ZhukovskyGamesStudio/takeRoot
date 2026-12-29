using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Подвалы под землёй: каждый показывается, когда в него спустились
public class BasementsView {
    private readonly BasementCover[] _covers = Object.FindObjectsByType<BasementCover>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

    public IEnumerable<Rect> Closed => _covers.Where(c => !c.IsOpened).Select(c => c.Area);

    // Вокруг них сплошная земля, и туман там не нужен
    public IEnumerable<RectInt> Opened => _covers.Where(c => c.IsOpened).SelectMany(c => c.Rooms);

    // На границе с землёй туман не оставляет каймы: иначе она видна вдоль стен разведанной комнаты
    public IEnumerable<Vector2Int> SoilAround => _covers.Where(c => c.IsOpened).SelectMany(c => c.SoilAround);

    // Возвращает, поменялся ли хоть один
    public bool UpdateOpened(HashSet<Vector2Int> openedCells, HashSet<Vector2Int> climberCells) {
        bool isChanged = false;
        foreach (BasementCover cover in _covers) {
            isChanged |= cover.UpdateOpened(openedCells, climberCells);
        }

        return isChanged;
    }

    public void Animate() {
        foreach (BasementCover cover in _covers) {
            cover.Animate();
        }
    }
}
