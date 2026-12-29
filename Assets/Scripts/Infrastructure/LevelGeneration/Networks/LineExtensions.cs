using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    public static class LineExtensions {
        public static void Merge(this Dictionary<Vector2Int, WireSides> lines, Dictionary<Vector2Int, WireSides> other) {
            foreach ((Vector2Int cell, WireSides sides) in other) {
                lines[cell] = lines.GetValueOrDefault(cell) | sides;
            }
        }

        public static void Merge(this WiringPlan wiring, WiringPlan other) {
            wiring.Wires.Merge(other.Wires);
            wiring.Points.AddRange(other.Points);
            wiring.Overhead.UnionWith(other.Overhead);
            foreach ((Vector2Int cell, Circuits load) in other.Loads) {
                wiring.Loads[cell] = wiring.Loads.GetValueOrDefault(cell) | load;
            }

            foreach ((FurniturePlan device, WirePoint socket) in other.Devices) {
                wiring.Devices[device] = socket;
            }
        }

        public static void Merge(this PlumbingPlan plumbing, PlumbingPlan other) {
            plumbing.Cold.Merge(other.Cold);
            plumbing.Hot.Merge(other.Hot);
            plumbing.Points.AddRange(other.Points);
        }
    }
}
