using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Кусок города: квартал, улица от перекрёстка до перекрёстка или сам перекрёсток. Здесь всё в клетках игры от угла города
    public class CityPiece {
        // В номере видно, что это за кусок: 10012 — двенадцатый квартал, 20003 — третья улица, 30001 — первый перекрёсток
        public const int KindStep = 10000;

        // Постоянный: один и тот же для любого, кто построил город из этого сида
        public int Number;
        public PieceKind Kind;
        public RectInt Bounds;

        public CityBlock Block;

        // Ось улицы от перекрёстка до перекрёстка
        public CityStreet Street;
        public List<Vector2> Points;

        // Перекрёстки в начале и в конце улицы. null — там тупик
        public CityPiece Start, End;

        // Середины перекрёстка. Их несколько, если улицы сошлись почти в одном месте
        public readonly List<Vector2> Nodes = new();
        public float Radius;

        // У квартала его улицы и перекрёстки между ними, у улицы её концы, у перекрёстка все, кто к нему подходит
        public readonly List<CityPiece> Streets = new(), Crossroads = new();

        // Какие кварталы по сторонам улицы
        public readonly List<CityPiece> Blocks = new();

        // Между какими местами на своей оси лежит сама улица, без перекрёстков по концам. Здесь трубы улицы встречаются с трубами перекрёстков
        public (float from, float to) GetSeams() {
            const float shortest = 2f;
            float length = CityCurve.GetLength(Points), from = Start == null ? 0f : Start.FindEdge(Points, 0f, 1f), to = End == null ? length : End.FindEdge(Points, length, -1f);
            if (to - from >= shortest) {
                return (from, to);
            }

            float middle = Mathf.Clamp((from + to) / 2f, shortest / 2f, length - shortest / 2f);
            return (middle - shortest / 2f, middle + shortest / 2f);
        }

        private float FindEdge(List<Vector2> line, float along, float step) {
            float length = CityCurve.GetLength(line);
            while (along >= 0f && along <= length && Nodes.Exists(n => Vector2.Distance(n, CityCurve.GetPoint(line, along).point) < Radius)) {
                along += step;
            }

            return Mathf.Clamp(along, 0f, length);
        }

        // Своя случайность: не зависит от того, с кем кусок загружен
        public int GetSeed(int citySeed) => (citySeed * 397 ^ Number * 1000003) & int.MaxValue;

        public static int GetNumber(PieceKind kind, int index) => (int)kind * KindStep + index;

        public override string ToString() => $"{Kind} {Number}";
    }

    public enum PieceKind {
        Block = 1,
        Street,
        Crossroad
    }
}
