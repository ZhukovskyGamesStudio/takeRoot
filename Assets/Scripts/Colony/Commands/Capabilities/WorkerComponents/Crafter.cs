using System.Threading;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using Survival;
using UnityEngine;
public class Crafter : MonoBehaviour, ICrafter {
	public float craftTime = 2f;
	private const float NoisePeriod = 3f;
	private float _nextNoise;
	private bool _isCrafting;
	private WorkerAnimator _animator;
	private IAsyncRunner _asyncRunner;
	private CancellationTokenSource _taskCts;

	public void Init(WorkerAnimator animator) {
		_animator = animator;
		_asyncRunner = ServiceLocator.Container.Single<IAsyncRunner>();
	}

	public void Craft(CraftingStation craftingStation) {
		if (_isCrafting) {
			return;
		}

		_taskCts = new CancellationTokenSource();
		DoCraft(craftingStation, _taskCts.Token).Forget();
	}

	private async UniTaskVoid DoCraft(CraftingStation craftingStation, CancellationToken token) {
		_isCrafting = true;
		_animator.LeanTo(craftingStation);
		_animator.PlayCraft();
		while (!token.IsCancellationRequested) {
			await _asyncRunner.Wait(this.GetWorkTime(craftTime), token);
			if (token.IsCancellationRequested) {
				break;
			}

			if (craftingStation.NeedsWater && !GetComponent<IWaterer>().TryTake(craftingStation)) {
				continue;
			}

			craftingStation.Craft();
			MakeNoise(craftingStation);
		}
	}

	// Станок стучит не чаще раза в несколько секунд, иначе шум слился бы в один непрерывный
	private void MakeNoise(CraftingStation station) {
		if (Time.time >= _nextNoise) {
			_nextNoise = Time.time + NoisePeriod;
			float loudness = ServiceLocator.Container.Single<IConfigsProvider>().Get<LootConfig>().CraftNoise;
			ServiceLocator.Container.Single<Survival.INoiseService>().Make(Vector2Int.RoundToInt(station.transform.position), loudness, GetComponent<AI.Settler>());
		}
	}

	public void Cancel() {
		if (_taskCts != null && !_taskCts.Token.IsCancellationRequested) {
			_taskCts.Cancel();
			_taskCts.Dispose();
			_taskCts = null;
			_animator.ResetToIdle();
			_isCrafting = false;
		}
	}
}