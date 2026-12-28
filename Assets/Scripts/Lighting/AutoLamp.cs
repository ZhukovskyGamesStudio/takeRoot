using System;
using CodeBase.Services;
using UniRx;
using UnityEngine;

// Лампа, которая сама загорается в сумерках и гаснет утром
public class AutoLamp : MonoBehaviour {
    // Лампы зажигаются не разом, а пока темнеет
    private const float DuskStart = 0.93f, DuskEnd = 0.7f;

    [SerializeField]
    private GameObject _light;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Какая доля таких ламп вообще работает")]
    private float _workingChance = 1f;

    [SerializeField]
    private bool _isOnAllDay;

    private IObservable<bool> _power = Observable.Return(true);
    private bool _isAlwaysWorking;

    // Лампа в доме со щитком горит, только пока до неё доходит ток. Вызывать сразу после создания
    public void Connect(IObservable<bool> power, bool isAlwaysWorking = false) {
        _power = power;
        _isAlwaysWorking = isAlwaysWorking;
    }

    private void Start() {
        // От места, а не от Random: у обоих игроков горят одни и те же лампы
        Vector2Int cell = Vector2Int.RoundToInt(transform.position);
        System.Random random = new(cell.x * 7919 + cell.y);
        random.Next();
        if (random.NextDouble() >= _workingChance && !_isAlwaysWorking) {
            _light.SetActive(false);
            return;
        }

        if (_isOnAllDay) {
            _power.Subscribe(_light.SetActive).AddTo(this);
            return;
        }

        float threshold = Mathf.Lerp(DuskEnd, DuskStart, (float)random.NextDouble());
        ServiceLocator.Container.Single<ILightingService>().SkyBrightness
            .CombineLatest(_power, (brightness, isPowered) => isPowered && brightness < threshold)
            .DistinctUntilChanged()
            .Subscribe(_light.SetActive)
            .AddTo(this);
    }
}
