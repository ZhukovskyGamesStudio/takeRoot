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

    private void Start() {
        // От места, а не от Random: у обоих игроков горят одни и те же лампы
        Vector2Int cell = Vector2Int.RoundToInt(transform.position);
        System.Random random = new(cell.x * 7919 + cell.y);
        random.Next();
        if (random.NextDouble() >= _workingChance) {
            _light.SetActive(false);
            return;
        }

        if (_isOnAllDay) {
            _light.SetActive(true);
            return;
        }

        float threshold = Mathf.Lerp(DuskEnd, DuskStart, (float)random.NextDouble());
        ServiceLocator.Container.Single<ILightingService>().SkyBrightness
            .Select(b => b < threshold)
            .DistinctUntilChanged()
            .Subscribe(_light.SetActive)
            .AddTo(this);
    }
}
