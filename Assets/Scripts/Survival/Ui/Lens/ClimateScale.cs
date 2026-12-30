using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Шкала линзы: ступени цвета. Плавный переход хуже читается, по нему не видно границы удобства
    [Serializable]
    public class ClimateScale {
        [Serializable]
        public struct Band {
            [Tooltip("Ступень кончается на этом значении")]
            public float Max;
            public Color Color;

            public Band(float max, int rgb) {
                Max = max;
                Color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }
        }

        public float Min;
        public List<Band> Bands = new();

        public Color GetColor(float value) {
            foreach (Band band in Bands) {
                if (value < band.Max) {
                    return band.Color;
                }
            }

            return Bands[^1].Color;
        }

        // Ступени кончаются там же, где удобство рас: 2…16 у роботов, 18…28 у растений
        public static ClimateScale CreateTemperature() => new() {
            Min = -25f,
            Bands = {
                new Band(-15f, 0x5B3FA8), new Band(2f, 0x3A62C8), new Band(10f, 0x2F97D8), new Band(16f, 0x4CC3CF),
                new Band(18f, 0xC9D2C0), new Band(23f, 0x8CC63F), new Band(28f, 0xD8C22E), new Band(34f, 0xE8842A), new Band(45f, 0xD23B2A)
            }
        };

        public static ClimateScale CreateHumidity() => new() {
            Min = 0f,
            Bands = { new Band(10f, 0xD9A441), new Band(30f, 0xE3CF7A), new Band(50f, 0xBFD39A), new Band(70f, 0x5FBFA8), new Band(90f, 0x2F8FC4), new Band(101f, 0x4A4FB8) }
        };
    }
}
