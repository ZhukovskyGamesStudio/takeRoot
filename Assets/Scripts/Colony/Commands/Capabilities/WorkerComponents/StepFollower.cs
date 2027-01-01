using System;
using System.Collections.Generic;
using UnityEngine;

// Второй игрок повторяет шаги, сделанные у хоста. Каждый приходит со своей длительностью, начинается оттуда, где тело стоит сейчас,
// и кончается ровно в клетке, поэтому расхождение не копится. Отстал — идёт быстрее, пока не догонит
public class StepFollower {
    private const int MaxBacklog = 12;
    private const float CatchUp = 0.5f, MaxGap = 1.5f, Noticeable = 0.05f;

    private readonly Transform _transform;
    private readonly StairsClimber _climber;
    private readonly WorkerAnimator _animator;
    private readonly Action<Vector3> _turn;
    private readonly LinkedList<Step> _steps = new();
    private Step _step;
    private Vector2 _from, _shown;
    private float _time;
    private (Vector2 place, bool isLeft)? _rest;

    public bool IsWalking { get; private set; }

    // Отброшенный ударом сам ногами не владеет: шаги подождут
    public bool IsHeld { get; set; }
    public bool IsHurrying { get; set; }
    public Vector2 Target => _step.To;

    public event Action<Vector2> Began;

    public StepFollower(Transform transform, StairsClimber climber, WorkerAnimator animator, Action<Vector3> turn) {
        _transform = transform;
        _climber = climber;
        _animator = animator;
        _turn = turn;
    }

    public void Add(Vector2 from, Vector2 to, float duration) {
        _rest = null;
        _steps.AddLast(new Step { From = from, To = to, Duration = duration });
        // Окно второго игрока зависло надолго: бежать через полдома уже поздно. После короткой заминки тело догоняет само
        if (_steps.Count > MaxBacklog) {
            _climber.End();
            while (_steps.Count > 1) {
                _steps.RemoveFirst();
            }

            TryBegin();
        }
    }

    // Где стоит тело у хоста. Когда шаги кончатся, оно встанет туда же
    public void Rest(Vector2 place, bool isLeft) => _rest = (place, isLeft);

    // У хоста шаг бросили на полпути. Всё пройденное до этого тело проходит, иначе после заминки окна оно перескакивало бы эти клетки
    public void Stop(Vector2 place) {
        _rest = null;
        if (_steps.Count == 0) {
            Clear();
            return;
        }

        Step last = _steps.Last.Value;
        last.Duration *= Mathf.Clamp(Vector2.Distance(last.From, place) / Mathf.Max(Vector2.Distance(last.From, last.To), Noticeable), 0.1f, 1f);
        last.To = place;
        _steps.Last.Value = last;
    }

    public void Place(Vector3 place) {
        Clear();
        _transform.position = place;
    }

    public void Clear() {
        _steps.Clear();
        _rest = null;
        _climber.End();
        Finish();
    }

    public void Update(float deltaTime) {
        if (IsHeld || !IsWalking && !TryBegin()) {
            return;
        }

        _time += deltaTime * (IsHurrying ? Mover.HurryMultiplier : 1f) * (1f + _steps.Count * CatchUp);
        // Больше шага за кадр не проходит: после зависания окна кадр длинный, и тело перелетело бы всё отставание разом
        if (_time >= _step.Duration) {
            float extra = _time - _step.Duration;
            _climber.End();
            _transform.position = _step.To;
            if (!TryBegin()) {
                Finish();
                return;
            }

            _time = Mathf.Min(extra, _step.Duration / 2f);
        }

        Show(_time / _step.Duration);
    }

    private bool TryBegin() {
        if (_steps.Count == 0) {
            StandAtRest();
            return false;
        }

        _step = _steps.First.Value;
        _steps.RemoveFirst();
        _from = _transform.position;
        if (Storeys.IsStairsStep(_step.From, _step.To) || (_from - _step.From).sqrMagnitude > MaxGap * MaxGap) {
            _transform.position = _from = _step.From;
        }

        _shown = _from;
        _time = 0f;
        IsWalking = _animator.IsWalking = true;
        IsHurrying = false;
        _climber.Begin(_from, _step.To);
        _turn(_step.To - _from);
        _animator.ShowMove();
        Began?.Invoke(_step.To);
        return true;
    }

    private void Show(float progress) {
        if (!_climber.TryMove(progress)) {
            // Тело сдвинул кто-то ещё: дальше идём оттуда
            Vector2 place = _transform.position;
            if (place != _shown) {
                _from = place;
            }

            _transform.position = Vector2.Lerp(_from, _step.To, Mathf.SmoothStep(0f, 1f, progress));
        }

        _shown = _transform.position;
    }

    private void Finish() {
        if (IsWalking) {
            IsWalking = false;
            _animator.ShowIdle();
            _animator.FinishWalk();
        }
    }

    private void StandAtRest() {
        if (_rest == null) {
            return;
        }

        (Vector2 place, bool isLeft) = _rest.Value;
        _rest = null;
        if (((Vector2)_transform.position - place).sqrMagnitude > Noticeable * Noticeable) {
            _transform.position = place;
        }

        _turn(isLeft ? Vector3.left : Vector3.right);
    }

    private struct Step {
        public Vector2 From, To;
        public float Duration;
    }
}
