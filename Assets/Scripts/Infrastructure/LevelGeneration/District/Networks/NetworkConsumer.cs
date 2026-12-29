using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Кого подключают и откуда можно начать траншею
    public class NetworkConsumer {
        public NetworkNode Node;

        // Клетки у стены и куда от неё идти. Нулевое направление — в любую сторону
        public readonly List<(Vector2Int cell, Vector2Int direction)> Starts = new();

        // Занятое самой вещью или зданием: туда доводят конец
        public RectInt Body;

        // Ввод в заданной клетке стены
        public static NetworkConsumer AtWall(NetworkNode node, Side side, NetworkGround ground) {
            const int maxPorch = 5;
            Vector2Int outside = side switch { Side.North => Vector2Int.up, Side.West => Vector2Int.left, Side.East => Vector2Int.right, _ => Vector2Int.down }, wall = Vector2Int.RoundToInt(node.Position);
            int depth = Enumerable.Range(2, maxPorch).FirstOrDefault(d => ground.GetDistanceToHouse(wall + outside * d) >= 2f);
            NetworkConsumer consumer = new() { Node = node, Body = new RectInt(wall, Vector2Int.one) };
            consumer.Starts.Add((wall + outside * Mathf.Max(depth, 2), outside));
            return consumer;
        }

        // Подойти можно с любой стороны
        public static NetworkConsumer Around(NetworkNode node, RectInt body, int distance) {
            NetworkConsumer consumer = new() { Node = node, Body = body };
            consumer.Starts.AddRange(GetRing(body, distance));
            return consumer;
        }

        // Клетки на расстоянии от прямоугольника, без углов, и направление от него
        public static IEnumerable<(Vector2Int cell, Vector2Int direction)> GetRing(RectInt body, int distance) {
            for (int x = body.xMin; x < body.xMax; x++) {
                yield return (new Vector2Int(x, body.yMin - distance), Vector2Int.down);
                yield return (new Vector2Int(x, body.yMax - 1 + distance), Vector2Int.up);
            }

            for (int y = body.yMin; y < body.yMax; y++) {
                yield return (new Vector2Int(body.xMin - distance, y), Vector2Int.left);
                yield return (new Vector2Int(body.xMax - 1 + distance, y), Vector2Int.right);
            }
        }
    }
}
