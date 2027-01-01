using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Здание целиком стоит в одной клетке карты: длинный дом на границе поделён на два, между ними проход. Решает это город, а не клетка,
    // поэтому соседние клетки, построенные порознь, сходятся край в край
    public static class CityCellFitter {
        // От стены до границы клетки
        public const int Margin = 2;

        // Куски ряда из одинаковых секций. Крайние стоят там же, где концы целого ряда, короче самого малого не бывает
        public static List<RectInt> Split(RectInt row, int unit, int extra = 0, int minUnits = 1) {
            List<RectInt> parts = new();
            for (int cell = Mathf.FloorToInt(row.xMin / (float)CityCells.Size); cell * CityCells.Size < row.xMax; cell++) {
                int left = Mathf.Max(row.xMin, cell * CityCells.Size + Margin), right = Mathf.Min(row.xMax, (cell + 1) * CityCells.Size - Margin);
                int units = (right - left - extra) / unit, width = units * unit + extra;
                if (units >= minUnits) {
                    parts.Add(new RectInt(left == row.xMin ? left : right == row.xMax ? right - width : left, row.yMin, width, row.height));
                }
            }

            return parts;
        }

        // То же для дома торцом к нам. Верхние этажи нарисованы над ним и тоже остаются в его клетке
        public static List<RectInt> SplitEndOn(RectInt column, int unit, int extra, int overhang) {
            List<RectInt> parts = new();
            for (int cell = Mathf.FloorToInt(column.yMin / (float)CityCells.Size); cell * CityCells.Size < column.yMax; cell++) {
                int bottom = Mathf.Max(column.yMin, cell * CityCells.Size + Margin), top = Mathf.Min(column.yMax, (cell + 1) * CityCells.Size - Margin - overhang);
                int units = (top - bottom - extra) / unit, height = units * unit + extra;
                if (units >= 1) {
                    parts.Add(new RectInt(column.xMin, bottom == column.yMin ? bottom : top == column.yMax ? top - height : bottom, column.width, height));
                }
            }

            return parts;
        }

        // На сколько отодвинуть здание, чтобы оно вместе с нарисованным верхом оказалось в одной клетке
        // front — сколько места нужно перед подъездами
        public static Vector2Int GetShift(RectInt area, int overhang, int front = Margin) => new(GetShift(area.xMin, area.xMax, Margin), GetShift(area.yMin, area.yMax + overhang, front));

        private static int GetShift(int from, int to, int before) {
            int cell = Mathf.FloorToInt((from + to) / 2f / CityCells.Size), min = cell * CityCells.Size + before, max = (cell + 1) * CityCells.Size - Margin;
            return from < min ? min - from : to > max ? max - to : 0;
        }
    }
}
