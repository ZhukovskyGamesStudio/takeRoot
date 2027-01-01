using System.Threading;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using Survival;
using UnityEngine;

public class Waterer : MonoBehaviour, IWaterer {
    [Header("Waterer Settings")]
    public float waterAmount = 15f;

    public float waterTime = 1.2f;

    // Столько приносят с улицы за раз
    public float scoopAmount = 75f;
    private float _carried;
    private bool _isWatering;

    private WorkerAnimator _animator;
    private IAsyncRunner _asyncRunner;
    private Survival.IWaterSupplyService _supply;
    private CancellationTokenSource _taskCts;

    private Survival.IWaterSupplyService Supply => _supply ??= ServiceLocator.Container.Single<Survival.IWaterSupplyService>();

    public bool HasWater(Component target) => _carried > 0f || Supply.HasWater(GetCell(target));
    public bool CanGetWater(Component target) => HasWater(target) || Supply.HasOpenWater;
    public void Scoop() => _carried = scoopAmount;

    public bool TryTake(Component target) {
        if (Supply.TryTake(GetCell(target), waterAmount)) {
            return true;
        }

        if (_carried <= 0f) {
            return false;
        }

        _carried -= waterAmount;
        return true;
    }

    public void Init(WorkerAnimator animator) {
        _animator = animator;
        _asyncRunner = ServiceLocator.Container.Single<IAsyncRunner>();
    }

    public void Water(CommandTarget target) {
        if (_isWatering) {
            return;
        }

        _taskCts = new CancellationTokenSource();
        DoWater(target, _taskCts.Token).Forget();
    }

    private async UniTaskVoid DoWater(CommandTarget target, CancellationToken token) {
        _isWatering = true;
        _animator.LeanTo(target);
        _animator.PlayWater();
        while (!token.IsCancellationRequested) {
            await _asyncRunner.Wait(this.GetWorkTime(waterTime), token);
            if (token.IsCancellationRequested) {
                break;
            }

            if (TryTake(target)) {
                target.Water(waterAmount);
            }
        }
    }

    private static Vector2Int GetCell(Component target) => Vector2Int.RoundToInt(target.transform.position);

    public void Cancel() {
        if (_taskCts != null && !_taskCts.Token.IsCancellationRequested) {
            _taskCts.Cancel();
            _taskCts.Dispose();
            _taskCts = null;
            _animator.ResetToIdle();
            _isWatering = false;
        }
    }
}
