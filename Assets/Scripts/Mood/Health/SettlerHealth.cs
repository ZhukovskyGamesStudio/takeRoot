using System;

namespace Survival {
    public class SettlerHealth {
        public static readonly Harm[] Harms = (Harm[])Enum.GetValues(typeof(Harm));

        public readonly float[] Exposure = new float[Harms.Length];
        public readonly int[] Stage = new int[Harms.Length];
        public float LastUpdate, NextUpdate;
    }
}
