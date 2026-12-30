using UnityEngine;

// Постройка, которую ставят не на пол, а в проём или на окно
public interface IPlacementRule {
    // Куда она встанет, если курсор в этой клетке, и какие клетки закроет. false — здесь ставить некуда
    bool TryFit(Vector2Int cell, out RectInt area);

    // Рисунок и сдвиг для этого места: проёмы бывают разной ширины
    Sprite GetView(RectInt area, out Vector3 offset);
}
