using UnityEngine;

namespace Survival {
    // Всё, что греет, холодит, увлажняет, сушит или светит: батарея, печка, станок, артефакт, сам робот.
    // Записывается в ActiveObjects<IClimateSource> в OnEnable и убирается в OnDisable
    public interface IClimateSource {
        Vector2Int Cell { get; }

        // Градусов в игровой час для комнаты в 100 клеток. Меньше нуля — холодит
        float Heat { get; }

        // Процентов влажности в игровой час для комнаты в 100 клеток. Меньше нуля — сушит
        float Moisture { get; }

        // Свет для растений в этой клетке и рядом, 0…1
        float Light { get; }
    }
}
