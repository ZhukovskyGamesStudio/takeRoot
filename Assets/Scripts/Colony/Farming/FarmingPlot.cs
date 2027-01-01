using System.Linq;
using CodeBase.Services;
using UniRx;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(WaterLevel))]
public class FarmingPlot : NetworkBehaviour {
    [SerializeField]
    public float DryThreshold = 0.3f;

    [SerializeField]
    public float GrowThreshold = 1f;

    [SerializeField]
    private SpriteRenderer _plotView, _plantView;

    [SerializeField]
    private Sprite _wateredSprite, _drySprite;

    [SerializeField]
    private Color _blueprintColor = Color.blue;

    [HideInInspector]
    public FarmingPlantType PlantType;

    [HideInInspector]
    public FarmingPlantState PlantState;

    private WaterLevel _waterLevel;

    [HideInInspector]
    public float GrowingLevel;

    private FarmingPlantConfig _plantConfig;
    private RoughLevel _sentGrowth;
    private (FarmingPlantType type, FarmingPlantState state) _sent;

    public FarmingPlantConfig PlantConfig => _plantConfig;
    public float WaterPercentage => _waterLevel != null ? _waterLevel.CurrentWater.Value / _waterLevel.maxWater : 0f;

    [HideInInspector]
    public AI.Settler Farmer;

    private void Awake() {
        _waterLevel = GetComponent<WaterLevel>();
    }

    private void Start() {
        if (IsHost) {
            Init();

            _waterLevel.ChangeWaterServerRpc(0);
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

        ChangeGrow(0);
    }

    // Растёт каждый кадр, а второму игроку уходит, только когда это заметно
    private void Sync() {
        bool isGrown = _sentGrowth.TrySend(GrowingLevel, GrowThreshold);
        if (isGrown || _sent != (PlantType, PlantState)) {
            _sent = (PlantType, PlantState);
            SyncPlantClientRpc(PlantType, PlantState, GrowingLevel);
        }
    }

    [ClientRpc]
    private void SyncPlantClientRpc(FarmingPlantType type, FarmingPlantState state, float growLevel) => Show(type, state, growLevel);

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<FarmingPlot>("farming plots", p => p.PlantType != FarmingPlantType.None, (writer, plot) => {
            writer.Write((int)plot.PlantType);
            writer.Write((int)plot.PlantState);
            writer.Write(plot.GrowingLevel);
        }, (reader, plot) => plot.Show((FarmingPlantType)reader.ReadInt32(), (FarmingPlantState)reader.ReadInt32(), reader.ReadSingle()));
    }

    private void Show(FarmingPlantType type, FarmingPlantState state, float growLevel) {
        if (type == FarmingPlantType.None) {
            _plantConfig = null;
        } else {
            _plantConfig = ServiceLocator.Container.Single<IConfigsProvider>().GetAll<FarmingPlantConfig>().First(c => c.PlantType == type);
        }

        PlantType = type;
        PlantState = state;
        GrowingLevel = growLevel;
        UpdatePlantView();
    }

    public void PlantFinished() {
        PlantState = FarmingPlantState.Growing;
        Sync();
    }

    [ServerRpc(RequireOwnership = false)]
    public void CutPlantServerRpc() {
        _plantConfig = null;
        PlantType = FarmingPlantType.None;
        PlantState = FarmingPlantState.None;
        GrowingLevel = 0;
        ChangeGrow(0);
    }

    [ServerRpc]
    public void ChangeWaterLevelServerRpc(float amount) {
        _waterLevel.ChangeWaterServerRpc(amount);
    }

    private void OnWaterLevelChanged(float value) {
        UpdatePlotDrySprite();

        if (PlantState == FarmingPlantState.Growing && _waterLevel.CurrentWater.Value <= DryThreshold) {
            PlantState = FarmingPlantState.WaitingForWater;
        } else if (PlantState == FarmingPlantState.WaitingForWater && _waterLevel.CurrentWater.Value > DryThreshold) {
            PlantState = FarmingPlantState.Growing;
        }

        Sync();
    }

    private void UpdatePlotDrySprite() {
        _plotView.sprite = _waterLevel.CurrentWater.Value <= DryThreshold ? _drySprite : _wateredSprite;
    }

    public void ChangeGrow(float amount) {
        if (PlantState == FarmingPlantState.Growing) {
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
        _plantView.color = PlantState == FarmingPlantState.WaitingForPlanting ? _blueprintColor : Color.white;
    }

    [ServerRpc]
    public void HarvestServerRpc() {
        var resourceManager = ServiceLocator.Container.Single<IResourceManager>();
        foreach (var drop in _plantConfig.DropOnHarvest) {
            resourceManager.SpawnResource(transform.position, drop.type, drop.amount);
        }

        PlantState = FarmingPlantState.Growing;
        ChangeGrow(-1);
    }

    public bool NeedsWatering() => PlantType != FarmingPlantType.None && PlantState != FarmingPlantState.WaitingForWater;

    public bool NeedsPlanting() => PlantState == FarmingPlantState.WaitingForPlanting;
    public bool CanBeHarvested() => PlantState == FarmingPlantState.ReadyToHarvest;

    private void OnEnable() {
        ActiveObjects<FarmingPlot>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<FarmingPlot>.Remove(this);
    }
}