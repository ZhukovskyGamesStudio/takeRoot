using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class WorkerAnimator : NetworkBehaviour, IAnimationStateReader {
    [SerializeField]
    private Animator _animator;
    
    [SerializeField]
    private ChangeMoodAnimator _changeMoodAnimator;

    private readonly int _hitSpeed = Animator.StringToHash("HitSpeed");

    private readonly int _idleStateHash = Animator.StringToHash("Idle");
    private readonly int _craftStateHash = Animator.StringToHash("Craft");
    private readonly int _waterStateHash = Animator.StringToHash("Water");
    private readonly int _searchStateHash = Animator.StringToHash("Search");
    private readonly int _hitStateHash = Animator.StringToHash("Hit");
    private readonly int _moveStateHash = Animator.StringToHash("Move");
    private readonly int _jumpStateHash = Animator.StringToHash("Jump");
    private readonly int _sleepStateHash = Animator.StringToHash("Sleep");

    public AnimatorState State { get; private set; }
    public event Action<AnimatorState> StateEntered;
    public event Action<AnimatorState> StateExited;

    public bool OnContactPointWhileMove;

    // Второй игрок ещё доигрывает шаги, а хост уже начал следующее дело: оно подождёт, пока дойдёт тело
    public bool IsWalking { get; set; }
    private readonly List<Action> _postponed = new();

    public void SetMood(Mood mood) => _changeMoodAnimator.SetMood(mood);
    
    
    private const float PixelSize = 1f / 32f;
    private const float LeanDistance = 8f * PixelSize;
    private const float LeanSpeed = 2f;
    private const float StraightenDelay = 0.7f;

    private Transform _view, _body;
    private Vector3 _viewOrigin;
    private Vector2 _lean, _targetLean;
    private float _straightenTime = float.PositiveInfinity;
    private int _shown;

    private void Awake() {
        _view = _animator.transform;
        _viewOrigin = _view.localPosition;
        _body = _view.parent != null ? _view.parent : _view;
    }

    // Состояние включаем напрямую: неиспользованный триггер Idle оставался взведённым и сбивал следующую анимацию
    private void Show(int stateHash) {
        _shown = stateHash;
        if (stateHash == _idleStateHash) {
            _animator.Play(stateHash);
        } else {
            _animator.Play(stateHash, 0, 0f);
        }
    }

    // Спит, работает или стоит, придвинувшись к предмету. Идущего покажут его следующие шаги
    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<WorkerAnimator>("poses", a => a._shown != 0 && a._shown != a._idleStateHash && a._shown != a._moveStateHash, (writer, animator) => {
            writer.Write(animator._shown);
            writer.Write(animator._targetLean);
        }, (reader, animator) => {
            animator.Show(reader.ReadInt32());
            animator.Lean(reader.ReadPosition());
        });
    }

    private void Play(int stateHash) {
        Show(stateHash);
        PlayClientRpc(stateHash);
    }

    [ClientRpc]
    private void PlayClientRpc(int stateHash) => Repeat(() => Show(stateHash));

    // У хоста всё уже сделано, повторяет только второй игрок
    private void Repeat(Action action) {
        if (IsServer) {
            return;
        }

        if (IsWalking) {
            _postponed.Add(action);
        } else {
            action();
        }
    }

    // Ходьбу у каждого показывает его собственное тело, по сети она не идёт. Начался новый шаг — отложенное уже в прошлом
    public void ShowMove() {
        _postponed.Clear();
        Show(_moveStateHash);
        Straighten(0f);
    }

    public void ShowIdle() {
        Show(_idleStateHash);
        Straighten(StraightenDelay);
        OnContactPointWhileMove = false;
    }

    public void FinishWalk() {
        IsWalking = false;
        foreach (Action action in _postponed) {
            action();
        }

        _postponed.Clear();
    }

    // Поселенец стоит в центре клетки, а за работой придвигается к предмету и поворачивается к нему
    public void LeanTo(Component target) {
        if (target == null || !target.TryGetComponent(out GridObject grid)) {
            return;
        }

        Vector2Int cell = Vector2Int.RoundToInt(_body.position);
        Vector2 closest = grid.GetObjectPositions().Select(p => (Vector2)p).OrderBy(p => (p - cell).sqrMagnitude).First();
        Vector2 lean = new Vector2(Math.Sign(closest.x - cell.x), Math.Sign(closest.y - cell.y)) * LeanDistance;
        Lean(lean);
        LeanClientRpc(lean);
    }

    [ClientRpc]
    private void LeanClientRpc(Vector2 lean) => Repeat(() => Lean(lean));

    private void Lean(Vector2 lean) {
        _targetLean = lean;
        _straightenTime = float.PositiveInfinity;
        if (lean.x != 0f) {
            Vector3 scale = _body.localScale;
            _body.localScale = new Vector3(Mathf.Abs(scale.x) * Mathf.Sign(lean.x), scale.y, scale.z);
        }
    }

    // Не сразу: между ударами поселенец не должен отходить от предмета
    private void Straighten(float delay) {
        _straightenTime = Time.time + delay;
    }

    [ClientRpc]
    private void StraightenClientRpc(float delay) => Repeat(() => Straighten(delay));

    // Аниматор тоже пишет в этот объект, поэтому сдвигаем после него. Шаг — целый пиксель
    private void LateUpdate() {
        if (Time.time >= _straightenTime) {
            _targetLean = Vector2.zero;
        }

        if (_lean == Vector2.zero && _targetLean == Vector2.zero) {
            return;
        }

        _lean = Vector2.MoveTowards(_lean, _targetLean, LeanSpeed * Time.deltaTime);
        Vector3 scale = _body.lossyScale;
        _view.localPosition = _viewOrigin + new Vector3(Snap(_lean.x) / scale.x, Snap(_lean.y) / scale.y);
    }

    private static float Snap(float value) => Mathf.Round(value / PixelSize) * PixelSize;

    public void PlayCraft() {
        Play(_craftStateHash);
    }
    public void PlayBuild() {
        Play(_hitStateHash);
    }

    public void PlayWater() {
        Play(_waterStateHash);
    }

    public void PlaySearch() {
        Play(_searchStateHash);
    }

    public void PlayHit() {
        Play(_hitStateHash);
    }

    public void PlaySleep() {
        Play(_sleepStateHash);
        Straighten(0f);
        StraightenClientRpc(0f);
    }

    public void ResetToIdle() {
        ShowIdle();
        PlayClientRpc(_idleStateHash);
        StraightenClientRpc(StraightenDelay);
    }

    public void DoJump() {
        Play(_jumpStateHash);
    }

    public void SetHitSpeedMultiplier(float multiplier) {
        _animator.SetFloat(_hitSpeed, multiplier);
    }

    public void EnteredState(int stateHash) {
        State = StateFor(stateHash);
        StateEntered?.Invoke(State);
    }

    public void ExitedState(int stateHash) {
        StateExited?.Invoke(StateFor(stateHash));
    }

    private AnimatorState StateFor(int stateHash) {
        AnimatorState state;
        if (stateHash == _moveStateHash) {
            state = AnimatorState.Move;
        } else if (stateHash == _idleStateHash) {
            state = AnimatorState.Idle;
        } else if (stateHash == _waterStateHash) {
            state = AnimatorState.Water;
        } else if (stateHash == _craftStateHash) {
            state = AnimatorState.Craft;
        } else if (stateHash == _searchStateHash) {
            state = AnimatorState.Search;
        } else if (stateHash == _hitStateHash) {
            state = AnimatorState.Hit;
        } else if (stateHash == _jumpStateHash) {
            state = AnimatorState.Jump;
        } else if (stateHash == _sleepStateHash) {
            state = AnimatorState.Sleep;
        } else {
            state = AnimatorState.None;
        }

        return state;
    }
}

[Serializable]
public enum AnimatorState {
    None,
    Idle,
    Move,
    Hit,
    Craft,
    Water,
    Search,
    Jump,
    Sleep,
    Attack
}