using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Течь. Чинят её так же, как переключают кран: приказ тот же, но подходов нужно несколько
    public class PipeLeak : IHouseSwitch, INamedClimateSource {
        private readonly int _steps;
        private readonly Action<PipeLeak> _step;

        public int Id { get; }
        public Room Room { get; }
        public Vector2Int Place { get; }
        public IReadOnlyList<Vector2Int> StandingCells { get; }
        public float Moisture { get; }
        public int StepsDone { get; private set; }

        // 0…1
        public float Progress => (float)StepsDone / _steps;
        public bool IsRepaired => StepsDone >= _steps;

        public Vector2Int Cell => Place;
        public float Heat => 0f;
        public float Light => 0f;
        public string NameKey => "лопнувшая труба";
        public string StateKey => IsRepaired ? "починена" : StepsDone > 0 ? "чинят" : "течёт";
        public int Number => 0;
        public bool IsOn => IsRepaired;
        public bool IsLive => IsRepaired;

        public PipeLeak(int id, Room room, Vector2Int place, IReadOnlyList<Vector2Int> standingCells, float moisture, int steps, Action<PipeLeak> step) {
            Id = id;
            Room = room;
            Place = place;
            StandingCells = standingCells;
            Moisture = moisture;
            _steps = steps;
            _step = step;
        }

        // У второго игрока: сколько уже починил хост
        public void ShowSteps(int steps) {
            StepsDone = steps;
        }

        public void Switch() {
            StepsDone++;
            _step(this);
        }
    }
}
