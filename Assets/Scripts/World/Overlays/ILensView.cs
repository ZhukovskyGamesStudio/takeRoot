using UnityEngine;

// Кусок линзы, который обновляется сам по себе: этаж дома или квадрат улицы. Все сразу обновлять долго
public interface ILensView {
    // Место на карте
    RectInt Area { get; }
    void Refresh();
}
