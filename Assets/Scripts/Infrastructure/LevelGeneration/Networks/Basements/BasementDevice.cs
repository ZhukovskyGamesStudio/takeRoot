using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Патрубки оборудования подвала: трубы садятся на них сверху. Точки от левого нижнего угла места, как на рисунке
    public static class BasementDevice {
        // Входы, выходы и их верх. У тепла сначала подача, потом обратка
        private static readonly Dictionary<FurnitureType, (int[] Inputs, int[] Outputs, int Top)> Flanges = new() {
            { FurnitureType.HeatSubstation, (new[] { 24, 48 }, new[] { 112, 136 }, 112) },
            { FurnitureType.WaterMeterNode, (new[] { 10 }, new[] { 86 }, 56) },
            { FurnitureType.WaterPump, (new[] { 14 }, new[] { 82 }, 72) },
            { FurnitureType.TelecomRack, (new[] { 20 }, new[] { 44 }, 160) }
        };

        public static Vector3 GetInput(FurniturePlan device, int index = 0) => GetPoint(device, Flanges[device.Type].Inputs[index]);

        public static Vector3 GetOutput(FurniturePlan device, int index = 0) => GetPoint(device, Flanges[device.Type].Outputs[index]);

        // Все патрубки, на которые садятся трубы, а не кабели
        public static IEnumerable<Vector3> GetPipeFlanges(FurniturePlan device) => device.Type == FurnitureType.TelecomRack ? Enumerable.Empty<Vector3>() : Flanges[device.Type].Inputs.Concat(Flanges[device.Type].Outputs).Select(p => GetPoint(device, p));

        // До какой высоты предмет мешает трубам. Рисунок выше предмета на его глубину
        public static float GetTop(FurniturePlan device) {
            const float gap = 0.25f;
            return Flanges.ContainsKey(device.Type) ? GetPoint(device, 0).z - gap : FurnitureShapes.Get(device.Type).Height - device.Footprint.height;
        }

        public static bool HasFlanges(FurniturePlan device) => Flanges.ContainsKey(device.Type);

        // Сколько клеток рисунка трубы не загораживают. На сами патрубки они садятся
        public static float GetDrawnTop(FurniturePlan device) {
            const int flange = 10;
            return (Flanges[device.Type].Top - flange) / 32f;
        }

        // Верх рисунка
        public static float GetRoof(FurniturePlan device) => Flanges[device.Type].Top / 32f;

        private static Vector3 GetPoint(FurniturePlan device, int pixel) {
            RectInt place = device.Footprint;
            float x = place.xMin - 0.5f + (device.IsMirrored ? place.width * 32 - pixel : pixel) / 32f, y = place.center.y - 0.5f;
            return new Vector3(x, y, place.yMin - 0.5f + Flanges[device.Type].Top / 32f - y);
        }
    }
}
