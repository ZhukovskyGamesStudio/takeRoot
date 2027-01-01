using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Раз в несколько дней к дому приходит чужой и просится жить. Решает игрок его расы, без ответа он уходит
    public class GuestService : IGuestService, IUpdatable {
        private const int Accept = 0, Refuse = 1;
        private const float Period = 0.5f, MaxLeavingHours = 12f;

        private readonly PopulationConfig _config;
        private readonly IPopulationService _population;
        private readonly IQuestionService _questions;
        private readonly ITraitService _traits;
        private readonly INetworkService _network;
        private readonly IPathfindService _paths;
        private readonly IGridService _grid;
        private readonly IUpdateService _update;
        private readonly StartPlaces _places;
        private readonly GameClock _time;
        private readonly List<Visit> _visits = new();
        private int _nextDay;
        private float _nextCheck;

        // places == null на нарисованной карте: там гостей присылает OccurenceService
        public GuestService(PopulationConfig config, IPopulationService population, IQuestionService questions, ITraitService traits, INetworkService network, IPathfindService paths, IGridService grid,
            IUpdateService update, StartPlaces places, GameClock time) {
            _config = config;
            _population = population;
            _questions = questions;
            _traits = traits;
            _network = network;
            _paths = paths;
            _grid = grid;
            _update = update;
            _places = places;
            _time = time;
            _nextDay = config.FirstGuestDay;
            if (places != null) {
                update.Register(this);
            }
        }

        public void Update() {
            if (!_network.IsHost || Time.time < _nextCheck) {
                return;
            }

            _nextCheck = Time.time + Period;
            _visits.RemoveAll(IsOver);
            if (_time.Day < _nextDay) {
                return;
            }

            _nextDay = _time.Day + Random.Range(_config.DaysBetweenGuests.x, _config.DaysBetweenGuests.y + 1);
            // Приходит тот, кого в поселении меньше
            int plants = _population.Count(Race.Plants), robots = _population.Count(Race.Robots);
            if (plants + robots > 0) {
                Invite(plants <= robots ? Race.Plants : Race.Robots);
            }
        }

        public void Invite(Race race) {
            List<Vector2Int> waiting = _places.Porch.Where(IsFree).ToList();
            if (!_population.HasRoomFor(race) || waiting.Count == 0) {
                return;
            }

            Vector2Int place = waiting[Random.Range(0, waiting.Count)];
            List<Vector2Int> from = _places.Edge.Where(c => IsFree(c) && _paths.IsReachable(c, place)).ToList();
            if (from.Count == 0) {
                return;
            }

            List<SpeciesConfig> species = _config.Species.Where(s => s.Race == race).ToList();
            Subrace subrace = species[Random.Range(0, species.Count)].Subrace;
            AI.Settler settler = _population.SpawnGuest(subrace, from[Random.Range(0, from.Count)]);
            settler.VisitPlace = place;
            Visit visit = new() { Settler = settler };
            visit.Question = new Question {
                To = race,
                Line = Phrase.Of("{0} просится к вам", (Phrase)subrace.GetNameKey()),
                Title = settler.Data.names.Name,
                Text = subrace.GetNameKey(),
                Portrait = subrace.ToString(),
                Marks = _traits.Get(settler).Select(t => new QuestionMark { Icon = "trait_" + t, Name = _traits.GetName(t), Hint = _traits.GetDescription(t) }).ToList(),
                Answers = new Phrase[] { "Принять", "Отказать" },
                DefaultAnswer = Refuse,
                OnAnswered = answer => OnAnswered(visit, answer)
            };
            _visits.Add(visit);
            _questions.Ask(visit.Question, _config.GuestWaitHours);
        }

        private bool IsFree(Vector2Int cell) => !_grid.IsOccupiedPos(new Vector3(cell.x, cell.y));

        private void OnAnswered(Visit visit, int answer) {
            visit.Question = null;
            if (answer == Accept) {
                _visits.Remove(visit);
                _population.Accept(visit.Settler);
                return;
            }

            Vector2Int place = visit.Settler.PosOnGrid;
            List<Vector2Int> ways = _places.Edge.Where(c => IsFree(c) && visit.Settler.Mover.HasPath(c)).OrderBy(c => (c - place).sqrMagnitude).ToList();
            visit.Settler.VisitPlace = ways.Count > 0 ? ways[0] : null;
            visit.LeaveUntil = ways.Count > 0 ? _time.Hours + MaxLeavingHours : 0f;
        }

        // Погиб, ушёл за край или застрял по дороге
        private bool IsOver(Visit visit) {
            if (visit.Settler == null || visit.Settler.Data.Dead) {
                if (visit.Question != null) {
                    _questions.Withdraw(visit.Question);
                }

                return true;
            }

            if (visit.Question != null || _time.Hours < visit.LeaveUntil && !visit.Settler.Mover.IsAtPosition(visit.Settler.VisitPlace.Value)) {
                return false;
            }

            visit.Settler.NetworkObject.Despawn();
            return true;
        }

        public void Dispose() {
            _update.Unregister(this);
        }

        private class Visit {
            public AI.Settler Settler;

            // null, когда ответ уже есть и гость уходит
            public Question Question;
            public float LeaveUntil;
        }
    }
}
