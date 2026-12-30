using System.Collections.Generic;
using System.Linq;
using AI.Node;
using CodeBase.Services;
using Survival;
using UnityEngine;

namespace AI.Behaviors {
    // Свободное время: устроиться там, где удобно, послушать музыку, поболтать с соседом или просто пройтись.
    // Каждое занятие длится не меньше нескольких секунд, поэтому поселенцы не мечутся
    public class Behavior_Leisure : BTNode {
        private const float MinPause = 4f, MaxPause = 11f, FirstPause = 1.5f;
        private const float RestMin = 25f, RestMax = 60f, SettleMin = 12f, SettleMax = 30f, ChatTime = 7f;

        // Чтобы сменить место, новое должно быть заметно лучше
        private const float WorthMoving = 4f, StrollLoss = 2f;
        private const float RelocatePause = 25f, FleePause = 3f, ChatPause = 110f, LeisurePause = 90f;
        private const float LeisureDistance = 45f;
        private const int StrollRadius = 5, StrollTries = 6, NearTries = 8;
        private const string ChatKey = "болтовня с соседом";
        private const float ChatMood = 3f, ChatHours = 5f;

        private readonly Settler _settler;
        private readonly IComfortService _comfort;
        private readonly IMoodService _mood;
        private readonly ITraitService _traits;
        private readonly IRoomService _rooms;
        private Vector3? _way;
        private Settler _friend;
        private bool _isChatting;
        private float _stayTime, _waitUntil;
        private float _nextRelocateTime, _nextChatTime, _nextLeisureTime;

        private Vector2Int Cell => _settler.PosOnGrid;

        public Behavior_Leisure(Settler settler, IComfortService comfort) {
            _settler = settler;
            _comfort = comfort;
            _mood = ServiceLocator.Container.Single<IMoodService>();
            _traits = ServiceLocator.Container.Single<ITraitService>();
            _rooms = ServiceLocator.Container.Single<IRoomService>();
        }

        public override BTNodeState Evaluate() {
            if (!_settler.Data.IsIdle) {
                _settler.Data.IsIdle = true;
                _waitUntil = Time.time + Random.Range(FirstPause, MinPause);
            }

            if (_way != null) {
                Walk();
            } else if (Time.time >= _waitUntil) {
                StopChat();
                Choose();
            }

            return _state = BTNodeState.Running;
        }

        private void Walk() {
            if (!_settler.Mover.IsAtPosition(_way.Value)) {
                if (_settler.Mover.HasPath(_way.Value)) {
                    _settler.Mover.MoveTo(_way.Value);
                    return;
                }

                _friend = null;
                _stayTime = 0f;
            }

            _way = null;
            _waitUntil = Time.time + _stayTime;
            if (_friend != null) {
                Chat();
            }
        }

        private void Choose() {
            if (_comfort.IsHarmful(_settler, Cell)) {
                _nextRelocateTime = Mathf.Min(_nextRelocateTime, Time.time + FleePause);
            }

            if (TryRelocate() || TryEnjoy() || TryMeet() || TryStroll()) {
                return;
            }

            _waitUntil = Time.time + Random.Range(MinPause, MaxPause);
        }

        private bool TryRelocate() {
            if (Time.time < _nextRelocateTime) {
                return false;
            }

            // Там, где плохо уже сейчас, не ждут, пока станет совсем худо
            _nextRelocateTime = Time.time + (_comfort.IsHarmful(_settler, Cell) ? FleePause : RelocatePause) * Random.Range(0.8f, 1.4f);
            if (!_comfort.TryFindPlace(_settler, out Vector2Int place, out float score) || score < _comfort.GetScore(_settler, Cell) + WorthMoving) {
                return false;
            }

            Go(place, Random.Range(SettleMin, SettleMax));
            return true;
        }

        private bool TryEnjoy() {
            if (Time.time < _nextLeisureTime) {
                return false;
            }

            _nextLeisureTime = Time.time + LeisurePause * Random.Range(0.7f, 1.3f);
            foreach (ILeisurePlace place in ActiveObjects<ILeisurePlace>.All.Where(p => p.Suits(_settler)).OrderBy(p => (p.Cell - Cell).sqrMagnitude)) {
                if ((place.Cell - Cell).sqrMagnitude > LeisureDistance * LeisureDistance) {
                    return false;
                }

                if (TryPickNear(place.Cell, Mathf.Max(1f, place.Radius * 0.7f), out Vector2Int cell)) {
                    Go(cell, Random.Range(RestMin, RestMax));
                    return true;
                }
            }

            return false;
        }

        private bool TryMeet() {
            if (Time.time < _nextChatTime || _traits.Has(_settler, SettlerTrait.Loner)) {
                return false;
            }

            _nextChatTime = Time.time + ChatPause * Random.Range(0.7f, 1.5f);
            Room room = _rooms.Get(Cell);
            _friend = ActiveObjects<Settler>.All.Where(s => s != _settler && s.IsReady && s.Data.IsIdle && !s.Mover.IsMoving && (s.PosOnGrid - Cell).sqrMagnitude < 100 && _rooms.Get(s.PosOnGrid) == room)
                .OrderBy(s => (s.PosOnGrid - Cell).sqrMagnitude).FirstOrDefault();
            if (_friend == null || !TryPickNear(_friend.PosOnGrid, 1.5f, out Vector2Int cell)) {
                _friend = null;
                return false;
            }

            Go(cell, ChatTime);
            return true;
        }

        // Сосед мог уйти, пока к нему шли
        private void Chat() {
            Settler friend = _friend;
            if (!friend.IsReady || !friend.Data.IsIdle || (friend.PosOnGrid - Cell).sqrMagnitude > 4) {
                _friend = null;
                return;
            }

            _isChatting = true;
            Greet(_settler);
            Greet(friend);
        }

        private void Greet(Settler settler) {
            settler.WorkerAnimator.DoJump();
            _mood.Remember(settler, ChatKey, ChatMood, ChatHours);
        }

        private void StopChat() {
            if (_isChatting) {
                _settler.WorkerAnimator.ResetToIdle();
                if (_friend != null && _friend.IsReady && _friend.Data.IsIdle) {
                    _friend.WorkerAnimator.ResetToIdle();
                }
            }

            _isChatting = false;
            _friend = null;
        }

        private bool TryStroll() {
            float here = _comfort.GetScore(_settler, Cell);
            for (int i = 0; i < StrollTries; i++) {
                if (TryPickNear(Cell, StrollRadius, out Vector2Int cell, 1) && _comfort.GetScore(_settler, cell) > here - StrollLoss) {
                    Go(cell, Random.Range(MinPause, MaxPause));
                    return true;
                }
            }

            return false;
        }

        private bool TryPickNear(Vector2Int center, float radius, out Vector2Int cell, int tries = NearTries) {
            Room room = _rooms.Get(center);
            for (int i = 0; i < tries; i++) {
                cell = center + Vector2Int.RoundToInt(Random.insideUnitCircle * radius);
                if (cell != center && _rooms.Get(cell) == room && _comfort.IsFree(cell, _settler) && _settler.Mover.HasPath(cell)) {
                    return true;
                }
            }

            cell = default;
            return false;
        }

        private void Go(Vector2Int cell, float stayTime) {
            _way = new Vector3(cell.x, cell.y);
            _stayTime = stayTime;
        }

        public override void Reset() {
            if (!_settler.Data.IsIdle && _way == null && !_isChatting) {
                return;
            }

            StopChat();
            _way = null;
            _settler.Data.IsIdle = false;
        }
    }
}
