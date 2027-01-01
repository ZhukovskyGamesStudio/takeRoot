using System;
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

    public void SetMood(Mood mood) => _changeMoodAnimator.SetMood(mood);
    
    
    private const float PixelSize = 1f / 32f;
    private const float LeanDistance = 8f * PixelSize;
    private const float LeanSpeed = 2f;
    private const float StraightenDelay = 0.7f;

    private Transform _view, _body;
    private Vector3 _viewOrigin;
    private Vector2 _lean, _targetLean;
    private float _straightenTime = float.PositiveInfinity;

    private void Awake() {
        _view = _animator.transform;
        _viewOrigin = _view.localPosition;
        _body = _view.parent != null ? _view.parent : _view;
    }

    // Состояние включаем напрямую: неиспользованный триггер Idle оставался взведённым и сбивал следующую анимацию
    [ClientRpc]
    private void PlayClientRpc(int stateHash) {
        if (stateHash == _idleStateHash) {
            _animator.Play(stateHash);
        } else {
            _animator.Play(stateHash, 0, 0f);
        }
    }

    // Поселенец стоит в центре клетки, а за работой придвигается к предмету и поворачивается к нему
    public void LeanTo(Component target) {
        if (target == null || !target.TryGetComponent(out GridObject grid)) {
            return;
        }

        Vector2Int cell = Vector2Int.RoundToInt(_body.position);
        Vector2 closest = grid.GetObjectPositions().Select(p => (Vector2)p).OrderBy(p => (p - cell).sqrMagnitude).First();
        LeanClientRpc(new Vector2(Math.Sign(closest.x - cell.x), Math.Sign(closest.y - cell.y)) * LeanDistance);
    }

    [ClientRpc]
    private void LeanClientRpc(Vector2 lean) {
        _targetLean = lean;
        _straightenTime = float.PositiveInfinity;
        if (lean.x != 0f) {
            Vector3 scale = _body.localScale;
            _body.localScale = new Vector3(Mathf.Abs(scale.x) * Mathf.Sign(lean.x), scale.y, scale.z);
        }
    }

    // Не сразу: между ударами поселенец не должен отходить от предмета
    [ClientRpc]
    private void StraightenClientRpc(float delay) {
        _straightenTime = Time.time + delay;
    }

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
        PlayClientRpc(_craftStateHash);
    }
    public void PlayBuild() {
        PlayClientRpc(_hitStateHash);
    }

    public void PlayWater() {
        PlayClientRpc(_waterStateHash);
    }

    public void PlaySearch() {
        PlayClientRpc(_searchStateHash);
    }

    public void PlayHit() {
        PlayClientRpc(_hitStateHash);
    }

    public void PlayMove() {
        PlayClientRpc(_moveStateHash);
        StraightenClientRpc(0f);
    }

    public void PlaySleep() {
        PlayClientRpc(_sleepStateHash);
        StraightenClientRpc(0f);
    }

    public void ResetToIdle() {
        PlayClientRpc(_idleStateHash);
        StraightenClientRpc(StraightenDelay);
        OnContactPointWhileMove = false;
    }

    public void DoJump() {
        PlayClientRpc(_jumpStateHash);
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