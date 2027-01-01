using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using CodeBase.Services;
using Unity.Netcode;
using UnityEngine.Serialization;

public class Mover : NetworkBehaviour, IMovable, IPathfinderUser {
    [FormerlySerializedAs("moveSpeed"), Header("Movement Settings")]
    public float moveTime = 1f;

    public float gridSize = 1f;

    [SerializeField]
    private Line _linePrefab;

    [SerializeField]
    private GameObject _targetIcon;

    private GameObject _targetIconInstance;

    // Раны, аномалии и испуг. Настроение меняет сам moveTime
    public float SpeedFactor { get; set; } = 1f;

    private Vector2 _targetPosition;
    public const float HurryMultiplier = 2f;
    private const float StepPause = 0.05f;

    private Vector2 _stepTarget;
    private bool _isMoving, _isHurrying;
    private Coroutine _moveCoroutine;
    private IPathfindService _pathfindService;
    private IGridService _grid;
    private List<Vector2> _path = new List<Vector2>();
    private readonly List<Vector3> _linePoints = new List<Vector3>();
    private int _nextStep;
    private bool _linesShown;
    private Line _line;

    private Vector2 position => new(transform.position.x, transform.position.y);
    public bool IsMoving => _isMoving || _follower is { IsWalking: true };

    // Тело держит кто-то другой, например удар медведя. Шаги второму игроку в это время не нужны
    public bool IsHeld {
        get => _isHeld;
        set {
            _isHeld = value;
            if (_follower != null) {
                _follower.IsHeld = value;
            }
        }
    }

    [SerializeField]
    private bool RotateWhileMove = true;

    private WorkerAnimator _workerAnimator;
    private StairsClimber _climber;

    // Есть только у второго игрока: сам он никого не ведёт
    private StepFollower _follower;
    private bool _isHeld;

    public Vector2Int Cell => _climber?.Cell ?? Vector2Int.RoundToInt(transform.position);

    protected override void OnNetworkPostSpawn() {
        base.OnNetworkPostSpawn();
        _pathfindService = ServiceLocator.Container.Single<IPathfindService>();
        _grid = ServiceLocator.Container.Single<IGridService>();
        _climber = new StairsClimber(transform);
        if (!IsServer) {
            _follower = new StepFollower(transform, _climber, GetComponentInChildren<WorkerAnimator>(), RotateToMoveDirection);
            _follower.Began += to => _nextStep = _path?.IndexOf(to) ?? 0;
        }

        _targetIconInstance = Instantiate(_targetIcon);
        _targetIconInstance.SetActive(false);
        _line = Instantiate(_linePrefab);
        _line.gameObject.SetActive(false);
    }

    public override void OnDestroy() {
        if (_line != null) {
            Destroy(_line.gameObject);
        }

        if (_targetIconInstance != null) {
            Destroy(_targetIconInstance);
        }

        base.OnDestroy();
    }

    private void Update() {
        _follower?.Update(Time.deltaTime);
    }

    private void LateUpdate() {
        if (_linesShown) {
            UpdateLine();
        }
    }

    public void MoveTo(Vector2 targetPos) {
        if (_isMoving || _moveCoroutine != null) {
            if (_targetPosition != targetPos) {
                Redirect(targetPos);
            }

            return;
        }

        if (_path == null || _targetPosition != targetPos || !CanFollowPath()) {
            UpdatePath(targetPos);
        }

        if (_path == null) {
            return;
        }

        int indexOfNextStep = _path.IndexOf(GetGridPosition(position)) + 1;
        if (indexOfNextStep == 0 || indexOfNextStep == _path.Count) {
            return;
        }

        StepTo(_path[indexOfNextStep]);
    }

    // Путь устарел, если поселенца с него сдвинули или на следующей клетке что-то построили
    private bool CanFollowPath() {
        int current = _path.IndexOf(GetGridPosition(position));
        return current >= 0 && (current + 1 == _path.Count || !_grid.IsOccupiedPos(_path[current + 1]));
    }

    private void UpdatePath(Vector2 targetPos) {
        bool hadPath = _path != null;
        _targetPosition = targetPos;
        _path = _pathfindService.FindPath(position, targetPos, this);
        _nextStep = 1;
        // Недостижимую цель ищут каждый кадр
        if (hadPath || _path != null) {
            SetPathClientRpc(StepPath.Pack(_path), false);
        }
    }

    // Новый приказ посреди шага: сразу показываем новый путь и быстрее заканчиваем шаг
    private void Redirect(Vector2 targetPos) {
        _targetPosition = targetPos;
        _path = _pathfindService.FindPath(_stepTarget, targetPos, this);
        _nextStep = _isMoving ? 0 : 1;
        _isHurrying = true;
        SetPathClientRpc(StepPath.Pack(_path), true);
    }

    // Второму игроку путь нужен только для линии, поэтому сам он его не ищет
    [ClientRpc]
    private void SetPathClientRpc(byte[] path, bool isHurrying) {
        if (_follower == null) {
            return;
        }

        _path = StepPath.Unpack(path);
        _nextStep = _path == null ? 0 : _follower.IsWalking ? Mathf.Max(_path.IndexOf(_follower.Target), 0) : 1;
        _follower.IsHurrying |= isHurrying && _follower.IsWalking;
    }

    private void StepTo(Vector2 nextPos) {
        _nextStep = _path == null ? 0 : _path.IndexOf(nextPos);
        _stepTarget = nextPos;
        _isHurrying = false;
        Vector3 from = transform.localPosition;
        float duration = StairsClimber.GetDuration(from, nextPos, moveTime / SpeedFactor);
        if (!IsHeld) {
            StepClientRpc(from, nextPos, duration);
        }

        _moveCoroutine = StartCoroutine(MoveToCell(nextPos, duration, _workerAnimator));
    }

    [ClientRpc]
    private void StepClientRpc(Vector2 from, Vector2 to, float duration) => _follower?.Add(from, to, duration);

    public void Place(Vector3 place) {
        transform.position = place;
        PlaceClientRpc(place);
    }

    [ClientRpc]
    private void PlaceClientRpc(Vector3 place) => _follower?.Place(place);

    // Где стоит тело, если стоит. Второй игрок сверяется с этим, когда его шаги кончились
    public bool TryGetRest(out Vector2 place, out bool isLeft) {
        place = position;
        isLeft = transform.localScale.x < 0f;
        return !_isMoving && _moveCoroutine == null && !IsHeld;
    }

    public void SetRest(Vector2 place, bool isLeft) => _follower?.Rest(place, isLeft);

    public bool IsAtPosition(Vector2 target) {
        return GetGridPosition(position) == GetGridPosition(target) && !_isMoving;
    }

    public bool HasPath(Vector2 target) {
        // На лестнице тело нарисовано посреди стен, и путь оттуда не находится: ношу роняли на первой же ступеньке
        return _pathfindService.IsReachable(_climber?.Cell ?? position, target);
    }

    public void SetMoveTime(float time) {
        moveTime = time;
    }

    public void SwitchPathLine(bool isOn) {
        _linesShown = isOn;
        UpdateLine();
    }

    // Линия идёт от самого поселенца через оставшиеся клетки пути
    private void UpdateLine() {
        if (_line == null) {
            return;
        }

        bool isShown = _linesShown && _path != null && _nextStep >= 0 && _nextStep < _path.Count;
        _line.gameObject.SetActive(isShown);
        _targetIconInstance.SetActive(isShown);
        if (!isShown) {
            return;
        }

        _linePoints.Clear();
        _linePoints.Add(position);
        for (int i = _nextStep; i < _path.Count; i++) {
            // Другой этаж далеко на карте: линия доходит до лестницы
            if (Storeys.IsStairsStep(_linePoints[^1], _path[i])) {
                break;
            }

            _linePoints.Add(_path[i]);
        }

        _line.SetPoints(_linePoints);
        _targetIconInstance.transform.position = _path[^1];
    }

    private IEnumerator MoveToCell(Vector2 target, float duration, WorkerAnimator workerAnimator = null) {
        Vector3 target3 = new(target.x, target.y);
        Vector3 diff = target3 - transform.localPosition;

        RotateToMoveDirection(diff);
        workerAnimator?.ShowMove();
        yield return StartCoroutine(LerpFromTo(transform.localPosition, target3 * gridSize, duration, workerAnimator));
        workerAnimator?.ShowIdle();
        if (!_isHurrying) {
            yield return new WaitForSeconds(StepPause);
        }

        _moveCoroutine = null;
    }

    private IEnumerator LerpFromTo(Vector3 from, Vector3 to, float time, WorkerAnimator workerAnimator = null) {
        float elapsedTime = 0f;
        _isMoving = true;
        _climber.Begin(from, to);

        while (elapsedTime < time) {
            float t = elapsedTime / time;
            if (_climber.TryMove(t)) {
                elapsedTime += Time.deltaTime * (_isHurrying ? HurryMultiplier : 1f);
                yield return null;
                continue;
            }

            t = Mathf.SmoothStep(0f, 1f, t);
            if (workerAnimator == null) {
                transform.localPosition = Vector3.Lerp(from, to, t);
                elapsedTime += Time.deltaTime * (_isHurrying ? HurryMultiplier : 1f);
            } else if (!workerAnimator.OnContactPointWhileMove) {
                transform.localPosition = Vector3.Lerp(from, to, t);
                elapsedTime += Time.deltaTime * (_isHurrying ? HurryMultiplier : 1f);
            }

            yield return null;
        }

        _climber.End();
        transform.localPosition = to;
        _nextStep++;
        _isMoving = false;
    }

    private void RotateToMoveDirection(Vector3 diff) {
        if (!RotateWhileMove) {
            return;
        }

        if (diff.x < 0) {
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * -1, transform.localScale.y, transform.localScale.z);
        }

        if (diff.x > 0) {
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }
    }

    private Vector2 GetGridPosition(Vector2 worldPosition) {
        return new Vector2(Mathf.Round(worldPosition.x / gridSize) * gridSize, Mathf.Round(worldPosition.y / gridSize) * gridSize);
    }

    public void Stop() {
        StopHere();
        if (IsHeld) {
            return;
        }

        // Шаг по лестнице доходят до конца, пропадает только линия пути
        if (_climber.Cell != null) {
            SetPathClientRpc(StepPath.Pack(null), false);
        } else {
            StopClientRpc(position);
        }
    }

    [ClientRpc]
    private void StopClientRpc(Vector2 place) {
        if (_follower != null) {
            _path = null;
            _follower.Stop(place);
        }
    }

    private void StopHere() {
        // Посреди лестницы остановиться негде
        if (_climber.Cell != null) {
            _path = null;
            return;
        }

        _isMoving = false;
        if (_moveCoroutine != null) {
            StopCoroutine(_moveCoroutine);
            _path = null;
            _moveCoroutine = null;
        }
    }

    private void OnDrawGizmos() {
        if (_path == null) {
            return;
        }

        foreach (Vector2 pos in _path) {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(pos, new Vector3(gridSize, gridSize));
        }
    }

    public void Init(WorkerAnimator animator) {
        _workerAnimator = animator;
    }

    public void Cancel() {
        _workerAnimator.ResetToIdle();
    }
}