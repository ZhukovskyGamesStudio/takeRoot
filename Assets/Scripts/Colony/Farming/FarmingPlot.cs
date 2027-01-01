using System.Linq;
using CodeBase.Services;
using Survival;
using UniRx;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(WaterLevel))]
public class FarmingPlot : NetworkBehaviour {
    // С такого здоровья видно, что растение чахнет, а с такого оно совсем бурое
    private const float PaleHealth = 0.8f, WitheredHealth = 0.1f;

    // Земля сохнет и без растения
    private static readonly PlantNeeds BareSoil = new();

    [SerializeField]
    public float GrowThreshold = 1f;

    [SerializeField]
    private SpriteRenderer _plotView, _plantView;

    [SerializeField]
    private Sprite _wateredSprite, _drySprite;

    [SerializeField]
    private Color _blueprintColor = Color.blue;

    [SerializeField]
    private Color _witheredColor = new(1f, 0.5f, 0.3f);

    [HideInInspector]
    public FarmingPlantType PlantType;

    [HideInInspector]
    public FarmingPlantState PlantState;

    private WaterLevel _waterLevel;

    [HideInInspector]
    public float GrowingLevel;

    private FarmingPlantConfig _plantConfig;
    private PlantPlaces _places;
    private RoughLevel _sentGrowth, _sentHealth;
    private (FarmingPlantType type, FarmingPlantState state) _sent;

    public FarmingPlantConfig PlantConfig => _plantConfig;

    // 1 — здорово, 0 — погибло
    public float Health { get; private set; } = 1f;
    public Vector2Int Cell => Vector2Int.RoundToInt(transform.position);
    public PlantPlace Place => (_places ??= ServiceLocator.Container.Single<PlantPlaces>()).Get(Cell);

    // Доля полной скорости роста
    public float Speed => IsAlive && PlantState != FarmingPlantState.ReadyToHarvest ? Needs.GetSpeed(Place, WaterPercentage) : 0f;

    public bool IsAlive => PlantState is FarmingPlantState.Growing or FarmingPlantState.WaitingForWater or FarmingPlantState.ReadyToHarvest;
    private PlantNeeds Needs => _plantConfig != null ? _plantConfig.Needs : BareSoil;
    public float WaterPercentage => _waterLevel != null ? _waterLevel.CurrentWater.Value / _waterLevel.maxWater : 0f;

    [HideInInspector]
    public AI.Settler Farmer;

    private void Awake() {
        _waterLevel = GetComponent<WaterLevel>();
    }

    private void Start() {
        if (IsHost) {
            Init();

            _waterLevel.CurrentWater.Subscribe(OnWaterLevelChanged);
        } else {
            _waterLevel.CurrentWater.Subscribe(_ => UpdatePlotDrySprite());
        }
    }

    private void Init() {
        PlantType = FarmingPlantType.None;
        PlantState = FarmingPlantState.None;
        GrowingLevel = 0;
    }

    [ServerRpc(RequireOwnership = false)]
    public void ChangePlantServerRpc(FarmingPlantType type) {
        _plantConfig = ServiceLocator.Container.Single<IConfigsProvider>().GetAll<FarmingPlantConfig>().First(c => c.PlantType == type);
        PlantType = type;
        PlantState = FarmingPlantState.WaitingForPlanting;

        GrowingLevel = 0;
        Health = 1f;
        ChangeGrow(0);
    }

    // Второму игроку уходит, только когда перемену видно
    private void Sync() {
        bool isGrown = _sentGrowth.TrySend(GrowingLevel, GrowThreshold), isHealthChanged = _sentHealth.TrySend(Health, 1f);
        if (isGrown || isHealthChanged || _sent != (PlantType, PlantState)) {
            _sent = (PlantType, PlantState);
            SyncPlantClientRpc(PlantType, PlantState, GrowingLevel, Health);
        }
    }

    [ClientRpc]
    private void SyncPlantClientRpc(FarmingPlantType type, FarmingPlantState state, float growLevel, float health) => Show(type, state, growLevel, health);

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<FarmingPlot>("farming plots", p => p.PlantType != FarmingPlantType.None, (writer, plot) => {
            writer.Write((int)plot.PlantType);
            writer.Write((int)plot.PlantState);
            writer.Write(plot.GrowingLevel);
            writer.Write(plot.Health);
        }, (reader, plot) => plot.Show((FarmingPlantType)reader.ReadInt32(), (FarmingPlantState)reader.ReadInt32(), reader.ReadSingle(), reader.ReadSingle()));
    }

    private void Show(FarmingPlantType type, FarmingPlantState state, float growLevel, float health) {
        if (type == FarmingPlantType.None) {
            _plantConfig = null;
        } else {
            _plantConfig = ServiceLocator.Container.Single<IConfigsProvider>().GetAll<FarmingPlantConfig>().First(c => c.PlantType == type);
        }

        PlantType = type;
        PlantState = state;
        GrowingLevel = growLevel;
        Health = health;
        UpdatePlantView();
    }

    public void PlantFinished() {
        PlantState = GetGrowingState();
        Sync();
    }

    [ServerRpc(RequireOwnership = false)]
    public void CutPlantServerRpc() {
        _plantConfig = null;
        PlantType = FarmingPlantType.None;
        PlantState = FarmingPlantState.None;
        GrowingLevel = 0;
        Health = 1f;
        ChangeGrow(0);
    }

    // Прошло столько игровых часов. Только у хоста. Правда — растение погибло
    public bool Live(float hours) {
        PlantPlace place = Place;
        _waterLevel.Change(Needs.GetWaterChange(place) * hours * _waterLevel.maxWater);
        if (!IsAlive) {
            return false;
        }

        // Созревшее уже не пьёт, но мёрзнет, как и раньше
        float water = PlantState == FarmingPlantState.ReadyToHarvest ? 1f : WaterPercentage;
        Health = Mathf.Clamp01(Health + Needs.GetHealthChange(place, water) * hours);
        if (Health <= 0f) {
            Wither();
            return true;
        }

        ChangeGrow(Speed * hours / Needs.GrowHours);
        return false;
    }

    // Погибшее сажают заново, когда станет можно
    private void Wither() {
        PlantState = FarmingPlantState.WaitingForPlanting;
        GrowingLevel = 0f;
        Health = 1f;
        ChangeGrow(0f);
    }

    private void OnWaterLevelChanged(float value) {
        UpdatePlotDrySprite();

        if (PlantState is FarmingPlantState.Growing or FarmingPlantState.WaitingForWater) {
            PlantState = GetGrowingState();
        }

        Sync();
    }

    private FarmingPlantState GetGrowingState() => WaterPercentage > Needs.ThirstyWater ? FarmingPlantState.Growing : FarmingPlantState.WaitingForWater;

    private void UpdatePlotDrySprite() {
        _plotView.sprite = WaterPercentage <= Needs.ThirstyWater ? _drySprite : _wateredSprite;
    }

    public void ChangeGrow(float amount) {
        if (PlantState is FarmingPlantState.Growing or FarmingPlantState.WaitingForWater) {
            GrowingLevel += amount;
            GrowingLevel = Mathf.Clamp01(GrowingLevel);
        }

        if (GrowingLevel >= GrowThreshold) {
            PlantState = FarmingPlantState.ReadyToHarvest;
        }

        UpdatePlantView();
        Sync();
    }

    private void UpdatePlantView() {
        _plantView.sprite = _plantConfig != null ? _plantConfig.GetGrowthSpriteByLevel(GrowingLevel) : null;
        _plantView.color = PlantState == FarmingPlantState.WaitingForPlanting ? _blueprintColor : Color.Lerp(_witheredColor, Color.white, Mathf.InverseLerp(WitheredHealth, PaleHealth, Health));
    }

    [ServerRpc]
    public void HarvestServerRpc() {
        var resourceManager = ServiceLocator.Container.Single<IResourceManager>();
        foreach (var drop in _plantConfig.DropOnHarvest) {
            resourceManager.SpawnResource(transform.position, drop.type, drop.amount);
        }

        PlantState = GetGrowingState();
        ChangeGrow(-1);
    }

    public bool NeedsWatering() => PlantType != FarmingPlantType.None && PlantState != FarmingPlantState.WaitingForWater;

    // В мороз сажать незачем
    public bool NeedsPlanting() => PlantState == FarmingPlantState.WaitingForPlanting && Needs.CanStart(Place);

    public string GetStateKey() => PlantState switch {
        FarmingPlantState.WaitingForPlanting when Needs.CanStart(Place) => "ждёт посадки",
        FarmingPlantState.WaitingForPlanting => Place.Temperature > Needs.Temperatures.w ? "слишком жарко" : "холодно",
        FarmingPlantState.WaitingForWater => "сохнет",
        FarmingPlantState.ReadyToHarvest => "созрело",
        _ => Needs.GetStateKey(Place, 1f)
    };
    public bool CanBeHarvested() => PlantState == FarmingPlantState.ReadyToHarvest;

    private void OnEnable() {
        ActiveObjects<FarmingPlot>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<FarmingPlot>.Remove(this);
    }
}