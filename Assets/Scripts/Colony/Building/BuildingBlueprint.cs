using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Serialization;

public class BuildingBlueprint : NetworkBehaviour, IUpdatable {
    public Dictionary<ResourceType, int> RequiredResources = new();
    public Dictionary<ResourceType, int> ReservedRequiredResources = new();
    public Dictionary<ResourceType, int> ResourceStorage = new();
    public AI.Settler Builder;

    // Поселенец под прямым управлением, которому игрок поручил этот чертёж
    public AI.Settler OrderedTo;
    public bool IsOrdered => OrderedTo != null && !OrderedTo.Data.Dead && OrderedTo.Data.tactical.Blueprint == this;

    public string Name => _commandTarget.Data.MainInfoData.Name;
    public Vector3? InteractionPos => _gridObject.GetNeighborFreeTile();

    public Vector3? GetReachablePos(IMovable mover) => _gridObject.GetNeighborFreeTile(pos => mover.HasPath(pos));

    private CommandTarget _buildingPrefab;

    // Есть у занавеса и утепления: они встают в проём или на окно, а не на пол
    private IPlacementRule _placement;

    [FormerlySerializedAs("Builded")]
    public bool WasBuilded;

    public bool IsPlaced;
    private bool? _canPlace;
    private Vector3? _sentPosition;
    private int _buildPoints, _neededBuildPoints;

    // Каждый удар добавляет пачку пикселей за несколько резких кадров
    private const float RevealFrameTime = 1f / 12f;
    private const float RevealPerFrame = 0.34f;

    private static readonly int Reveal = Shader.PropertyToID("_Reveal");
    private static readonly int SpriteRect = Shader.PropertyToID("_SpriteRect");

    [SerializeField]
    private Material _revealMaterial;

    private SpriteRenderer _builtPart;
    private float _shownBuildPoints;
    private float _nextRevealTime;
    private MaterialPropertyBlock _revealProperties;

    [SerializeField]
    private SpriteRenderer _sprite;

    // Синий канал больше 1, иначе на коричневых спрайтах голубой оттенок превращается в серый
    [SerializeField]
    private Color _canPlaceColor = new(0.6f, 1.3f, 2.6f, 0.6f);

    [SerializeField]
    private Color _cantPlaceColor = new(1f, 0.4f, 0.4f, 0.6f);

    [SerializeField]
    private CommandTarget _commandTarget;

    [SerializeField]
    private Progress _progressBar;

    [SerializeField]
    private Collider2D _clickCollider;

    [SerializeField]
    private WorkplaceCellView _workplaceCellPrefab;

    private readonly List<WorkplaceCellView> _workplaceCells = new();
    private WorkplaceGuard _guard;
    private int _guardedBlueprints;
    private IUpdateService _update;
    private IGridService _grid;
    private GridObject _gridObject;
    private IBuildingService _buildingService;
    private IInputService _input;
    private Race _placedByRace = Race.None;
    private string _buildingName;
    private int _createdFrame;
    public Race PlacedByRace => _placedByRace;
    private INetworkService _networkService;

    private void Awake() {
        _networkService = ServiceLocator.Container.Single<INetworkService>();
        _update = ServiceLocator.Container.Single<IUpdateService>();
        _grid = ServiceLocator.Container.Single<IGridService>();
        _buildingService = ServiceLocator.Container.Single<IBuildingService>();
        _input = ServiceLocator.Container.Single<IInputService>();
        _gridObject = GetComponent<GridObject>();
        _createdFrame = Time.frameCount;
    }

    [ClientRpc]
    public void InitClientRpc(string biuldingName, Race placedByRace) => StartPlacing(biuldingName, placedByRace);

    private void StartPlacing(string biuldingName, Race placedByRace) {
        _placedByRace = placedByRace;
        _buildingName = biuldingName;
        IsPlaced = false;
        var cnfg = BuildingRecipeConfig.Find(ServiceLocator.Container.Single<IConfigsProvider>().GetAll<BuildingRecipeConfig>(), biuldingName);
        Init(cnfg);
        _buildingService.StartPlacing(this);
    }

    public void Init(BuildingRecipeConfig config) {
        _commandTarget.Data.MainInfoData = config.mainInfo;
        _progressBar.ProgressData.Needed = config.RequiredBuildPoints;

        _neededBuildPoints = config.RequiredBuildPoints;

        foreach (var kvp in config.Ingridients) {
            var type = kvp.Key;
            var amount = kvp.Value;
            RequiredResources.Add(type, amount);
            ReservedRequiredResources.Add(type, 0);
            ResourceStorage.Add(type, 0);
        }

        // Чертёж занимает ровно те же клетки, что и готовая постройка
        GridObject buildingGrid = config.BuildingPrefab.GetComponent<GridObject>();
        _gridObject.MultiplyGridOffset = buildingGrid.MultiplyGridOffset;
        _gridObject.Obstacle = false;
        var boxCollider2D = GetComponent<BoxCollider2D>();
        boxCollider2D.size = new Vector2(buildingGrid.SizeX, buildingGrid.SizeY);
        boxCollider2D.offset = (boxCollider2D.size - Vector2.one) / 2f;
        // Иконка в книге может быть другим рисунком с другой опорной точкой, поэтому берём спрайт самой постройки
        SpriteRenderer view = config.BuildingPrefab.transform.Find("View").GetComponent<SpriteRenderer>();
        _sprite.sprite = view.sprite;
        _sprite.transform.localPosition = view.transform.localPosition;

        _builtPart = Instantiate(_sprite, _sprite.transform.parent);
        _builtPart.color = Color.white;
        _builtPart.sharedMaterial = _revealMaterial;
        _builtPart.sortingOrder = _sprite.sortingOrder + 1;

        _buildingPrefab = config.BuildingPrefab;
        _placement = _buildingPrefab.GetComponent<IPlacementRule>();
        ShowBuiltPixels();
        ShowWorkplaces();
        //_update.Register(this);
    }

    private void ShowWorkplaces() {
        Dictionary<Vector2Int, RaceFlags> racesByCell = new();
        foreach (IWorkplace workplace in _buildingPrefab.GetComponents<IWorkplace>()) {
            foreach ((Transform point, RaceFlags races) in workplace.GetWorkplaces()) {
                if (point == null) {
                    continue;
                }

                Vector2Int cell = Vector2Int.RoundToInt(point.position - _buildingPrefab.transform.position);
                racesByCell.TryGetValue(cell, out RaceFlags known);
                racesByCell[cell] = known | races;
            }
        }

        foreach ((Vector2Int cell, RaceFlags races) in racesByCell) {
            WorkplaceCellView view = Instantiate(_workplaceCellPrefab, transform);
            view.transform.localPosition = new Vector3(cell.x, cell.y);
            view.SetRaces(races);
            _workplaceCells.Add(view);
        }
    }

    public IEnumerable<ResourceType> GetMissingResources() {
        return RequiredResources.Keys.Where(type => GetMissingAmount(type) > 0);
    }

    public int GetMissingAmount(ResourceType type) {
        return RequiredResources[type] - ReservedRequiredResources[type] - ResourceStorage[type];
    }

    public IEnumerable<Vector2Int> WorkplaceCells => GetWorkplaces().Select(p => p.cell);

    private List<(Vector2Int cell, RaceFlags races)> GetWorkplaces() => WorkplaceGuard.GetCells(_buildingPrefab.gameObject, transform.position).ToList();

    public bool CanBuild() {
        var canBuild = true;
        foreach (var kvp in RequiredResources) {
            var type = kvp.Key;
            var amount = kvp.Value;
            if (ResourceStorage[type] < amount) {
                canBuild = false;
            }
        }

        return canBuild;
    }

    public void Update() {
        if (IsPlaced) {
            RevealBuiltPart();
            return;
        }

        if (IsHost) {
            CheckObstacles();
        }

        if (_networkService.MyRace.Value != _placedByRace) {
            // В соло ставить чертёж за прежнего игрока уже некому, а незавершённый не даёт начать новый
            if (DevFlags.IsFakeOnline) {
                CancelPlacement();
            }

            return;
        }

        BuildingShadowMouseFollow();

        // Клик, поставивший прошлую постройку, к этой не относится
        if (Time.frameCount == _createdFrame) {
            return;
        }

        if (_input.GetMouseButtonDown(MouseButton.Right) || _input.GetKeyDown(KeyCode.Escape)) {
            CancelPlacement();
            return;
        }

        if (_input.GetMouseButtonDown(MouseButton.Left)) {
            TryPlaceBuildingBlueprint();
        }
    }

    // Построенная часть проявляется в настоящих цветах целыми пикселями, снизу вверх
    private void RevealBuiltPart() {
        if (_shownBuildPoints >= _buildPoints || Time.time < _nextRevealTime) {
            return;
        }

        _nextRevealTime = Time.time + RevealFrameTime;
        _shownBuildPoints = Mathf.Min(_buildPoints, _shownBuildPoints + RevealPerFrame);
        ShowBuiltPixels();
    }

    private void ShowBuiltPixels() {
        Rect rect = _sprite.sprite.textureRect;
        _revealProperties ??= new MaterialPropertyBlock();
        _builtPart.GetPropertyBlock(_revealProperties);
        _revealProperties.SetVector(SpriteRect, new Vector4(rect.x, rect.y, rect.width, rect.height));
        _revealProperties.SetFloat(Reveal, Mathf.Clamp01(_shownBuildPoints / Mathf.Max(1, _neededBuildPoints)));
        _builtPart.SetPropertyBlock(_revealProperties);
    }

    public override void OnDestroy() {
        if (IsPlaced) {
            _grid.Unplan(_gridObject);
        }

        _buildingService.CancelBlueprint(this);
        base.OnDestroy();
    }

    private void BuildingShadowMouseFollow() {
        Vector3 mousePosition = _input.GetWorldMousePosition();
        Vector3 newPosition = AdjustPositionToGrid(mousePosition);
        newPosition.z = transform.position.z;
        if (_placement != null && _placement.TryFit(Vector2Int.RoundToInt(newPosition), out RectInt area)) {
            newPosition = new Vector3(area.x, area.y, newPosition.z);
            FitTo(area);
        }

        if (_sentPosition == newPosition) {
            return;
        }

        // Свой чертёж идёт за курсором сразу, не дожидаясь хоста
        _sentPosition = newPosition;
        transform.position = newPosition;
        MoveToMouseServerRpc(newPosition);
    }

    [ServerRpc(RequireOwnership = false)]
    private void MoveToMouseServerRpc(Vector3 newPosition) {
        if (!IsPlaced) {
            MoveTo(newPosition);
        }
    }

    private void MoveTo(Vector3 newPosition) {
        UpdatePosClientRpc(newPosition);
        _gridObject.UpdatePosition();
    }

    [ClientRpc]
    private void UpdatePosClientRpc(Vector3 newPosition) {
        // Собственный курсор второго игрока уже дальше, чем этот ответ
        if (!IsHost && _networkService.MyRace.Value == _placedByRace) {
            return;
        }

        ShowAt(newPosition);
    }

    private void ShowAt(Vector3 newPosition) {
        transform.position = newPosition;
        if (_placement != null && _placement.TryFit(Vector2Int.RoundToInt(newPosition), out RectInt area)) {
            FitTo(area);
        }
    }

    // Второй игрок вернулся: и стоящие чертежи, и тот, что хост сейчас держит в курсоре
    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<BuildingBlueprint>("blueprints", b => b._buildingName != null && !b.WasBuilded, (writer, blueprint) => blueprint.Write(writer), (reader, blueprint) => blueprint.Read(reader));
    }

    private void Write(SharedWriter writer) {
        writer.Write(_buildingName);
        writer.Write((int)_placedByRace);
        writer.Write((Vector2)transform.position);
        writer.Write(IsPlaced);
        writer.Write(_canPlace ?? true);
        writer.Write(_buildPoints);
        foreach (ResourceType type in RequiredResources.Keys) {
            writer.Write(ResourceStorage[type]);
        }
    }

    private void Read(SharedReader reader) {
        string buildingName = reader.ReadString();
        Race placedByRace = (Race)reader.ReadInt32();
        if (_buildingName == null) {
            StartPlacing(buildingName, placedByRace);
        }

        Vector2 position = reader.ReadPosition();
        ShowAt(new Vector3(position.x, position.y, transform.position.z));
        if (reader.ReadBoolean() && !IsPlaced) {
            SetPlaced(transform.position);
        }

        SetCanPlace(reader.ReadBoolean());
        _buildPoints = reader.ReadInt32();
        _progressBar.ProgressData.Progress.Value = _buildPoints;
        _shownBuildPoints = _buildPoints;
        ShowBuiltPixels();
        foreach (ResourceType type in RequiredResources.Keys) {
            ResourceStorage[type] = reader.ReadInt32();
        }
    }

    private Vector3 AdjustPositionToGrid(Vector3 position) {
        return new Vector3(Mathf.Round(position.x), Mathf.Round(position.y), position.z);
    }

    private void CheckObstacles() {
        // Пока выбирали место, второй игрок мог поставить свой чертёж
        if (_guard == null || _buildingService.Blueprints.Count > _guardedBlueprints) {
            _guard = new WorkplaceGuard(_grid, _buildingService.Blueprints);
            _guardedBlueprints = _buildingService.Blueprints.Count;
        }

        bool canPlace = _placement == null ? _grid.CanBuild(_gridObject) && _guard.Allows(_gridObject, GetWorkplaces()) && _guard.KeepsPassages(_gridObject) : CanFitHere();
        if (_canPlace != canPlace) {
            SetCanPlaceClientRpc(canPlace);
        }
    }

    private bool CanFitHere() {
        Vector2Int cell = Vector2Int.RoundToInt(transform.position);
        return _placement.TryFit(cell, out RectInt area) && area.position == cell && !_grid.IsPlannedPos(transform.position);
    }

    private void FitTo(RectInt area) {
        Sprite sprite = _placement.GetView(area, out Vector3 offset);
        foreach (SpriteRenderer part in new[] { _sprite, _builtPart }) {
            part.sprite = sprite;
            part.transform.localPosition = offset;
        }

        _gridObject.MultiplyGridOffset = area.size - Vector2Int.one;
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.size = area.size;
        box.offset = (box.size - Vector2.one) / 2f;
        ShowBuiltPixels();
    }

    [ClientRpc]
    private void SetCanPlaceClientRpc(bool canPlace) => SetCanPlace(canPlace);

    private void SetCanPlace(bool canPlace) {
        _canPlace = canPlace;
        _sprite.color = canPlace ? _canPlaceColor : _cantPlaceColor;
    }

    private void TryPlaceBuildingBlueprint() {
        // Можно ли здесь ставить, точно знает хост, он же и объяснит отказ
        if (!IsHost) {
            PlaceAtServerRpc(transform.position);
        } else if (_canPlace == true) {
            Place();
        } else {
            ExplainRefusal();
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void PlaceAtServerRpc(Vector3 position) {
        if (IsPlaced) {
            return;
        }

        MoveTo(position);
        CheckObstacles();
        if (_canPlace == true) {
            Place();
        } else {
            ExplainRefusal();
        }
    }

    private void ExplainRefusal() {
        if (_placement != null || !_grid.CanBuild(_gridObject)) {
            return;
        }

        bool isPassage = _guard.Allows(_gridObject, GetWorkplaces());
        ServiceLocator.Container.Single<INotificationsService>().Show(NotificationType.Warning, isPassage ? "Здесь единственный проход" : "Здесь стоит работник, место занято", transform.position,
            isPassage ? "Мебель запрёт поселенцев. Оставьте им дорогу" : "К станкам и кроватям нужно подойти. Поставьте чертёж рядом", _placedByRace);
    }

    private void Place() {
        _update.Unregister(this);
        MoveTo(transform.position);
        SetPlacedClientRpc(transform.position);

        if (DevFlags.IsInstaBuild) {
            _buildPoints += 100000;
            Build();
        }

        WarnIfUnreachable();

        // Постройка остаётся в курсоре, чтобы поставить несколько подряд
        _buildingService.CreateBuildingBlueprint(_buildingName, _placedByRace);
    }

    // За запертой дверью чертёж молча ждал бы сутками
    private void WarnIfUnreachable() {
        Survival.OrderReach reach = new(ServiceLocator.Container.Single<IPathfindService>(), ServiceLocator.Container.Single<ISettlersService>());
        reach.Refresh();
        if (!reach.CanReach(_commandTarget, _placedByRace)) {
            ServiceLocator.Container.Single<INotificationsService>().Show(NotificationType.Warning, Localization.Get("Не дойти: {0}", Localization.Get(reach.GetObstacle(_commandTarget))), transform.position,
                "Чертёж остаётся: как только путь откроется, его построят", _placedByRace);
        }
    }

    [ClientRpc]
    private void SetPlacedClientRpc(Vector3 position) => SetPlaced(position);

    private void SetPlaced(Vector3 position) {
        IsPlaced = true;
        _buildingService.PlaceBlueprint(this);
        // Поставить могли туда, где курсор был мгновение назад
        transform.position = position;
        _gridObject.UpdatePosition();
        _grid.Plan(_gridObject, _buildingPrefab.GetComponent<GridObject>().Obstacle);
        _clickCollider.enabled = true;
        foreach (WorkplaceCellView cell in _workplaceCells) {
            cell.gameObject.SetActive(false);
        }
    }

    public void CancelPlacement() {
        CancelPlacementServerRpc(IsPlaced);
    }

    // Просьба убрать чертёж из курсора могла разминуться с установкой: стоящий от неё не пропадёт
    [ServerRpc(RequireOwnership = false)]
    private void CancelPlacementServerRpc(bool wasPlaced) {
        if (wasPlaced != IsPlaced) {
            return;
        }

        _update.Unregister(this);
        _buildingService.CancelBlueprint(this);
        Destroy(gameObject);
    }

    public void StoreResource(ResourceType type, int amount) {
        ResourceStorage[type] += amount;
        ReservedRequiredResources[type] -= amount;
        SyncStoredResourceClientRpc(type, ResourceStorage[type]);
    }

    [ClientRpc]
    private void SyncStoredResourceClientRpc(ResourceType type, int amount) {
        ResourceStorage[type] = amount;
    }

    public void Build() {
        SyncBuildPointsClientRpc(_buildPoints + 1);
        if (_buildPoints < _neededBuildPoints) {
            return;
        }

        _buildingService.Build(this);
        WasBuilded = true;
        //TODO: move instantiate to service
        CommandTarget building = _networkService.InstantiateAndSpawn(_buildingPrefab, transform.position);
        building.GetComponent<GridObject>().OccupyTiles();

        Destroy(gameObject);
    }

    [ClientRpc]
    private void SyncBuildPointsClientRpc(int buildPoints) {
        _buildPoints = buildPoints;
        _progressBar.ProgressData.Progress.Value = buildPoints;
    }

    public void Dispose() {
        _update.Unregister(this);
    }
}