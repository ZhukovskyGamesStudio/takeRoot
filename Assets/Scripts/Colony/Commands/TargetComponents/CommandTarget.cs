using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Settlers.Test;
using Survival;
using Unity.Netcode;
using UnityEngine;

public class CommandTarget : NetworkBehaviour, ICommandable {
    private static readonly int Work = Animator.StringToHash("Work");
    private const float MaxOverhang = 3f;
    private const float PixelSize = 1f / 32f;
    private const float RefusalStepTime = 0.06f;
    private const int RefusalSteps = 14;
    private static readonly int[] RefusalShifts = { 2, -2, 2, -2, 1, -1 };
    private static readonly int Idle = Animator.StringToHash("Idle");
    public CommandTargetData Data;

    [HideInInspector]
    public JobType JobCapabilities { get; private set; }

    public PlannedJobView PlannedJob;
    public bool UseAnimatorWhenPerform = true;
    public Animator PerformingAnimator;

    public Transform InteractPosition;
    public List<Vector3> InteractPositions => _gridObject.GetFreeNeighbors();

    [HideInInspector]
    public int CurrentJobId = -1;

    //public JobType CurrentJobType = JobType.None;
    [HideInInspector]
    public bool Reserved;

    // Id из Data расставляется только объектам сцены, у построенных и выпавших он совпадает
    private int JobId => (int)NetworkObjectId;

    private Health _health;
    private SearchableObj _searchable;
    private WaterLevel _waterLevel;
    private GridObject _gridObject;
    private Coroutine _refusal;
    private bool _isBlocked, _isPerforming;
    private IFogOfWarService _fog;
    private IGridService _grid;

    private void Start() {
        TryGetComponent(out _health);
        if (TryGetComponent(out _searchable) && !_searchable.Searched) {
            AddCapability(JobType.Search);
            _searchable.onSearched += OnSearched;
        } else {
            AllowDestroy();
        }

        if (TryGetComponent(out _waterLevel)) {
            AddCapability(JobType.Water);
        }

        if (TryGetComponent(out Transportable _)) {
            AddCapability(JobType.Transport);
        }

        _gridObject = GetComponent<GridObject>();
        _gridObject.UpdatePosition();
        FitCollider();
    }

    // Кликается сам предмет, а не пустые клетки вокруг него. У чертежа зона задана клетками постройки
    private void FitCollider() {
        if (TryGetComponent(out BuildingBlueprint _) || !TryGetComponent(out BoxCollider2D box) ||
            !TryGetDrawnBounds(out Rect area)) {
            return;
        }

        Vector2 min = transform.InverseTransformPoint(area.min);
        Vector2 max = transform.InverseTransformPoint(area.max);
        box.offset = (min + max) / 2f;
        box.size = new Vector2(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y));
    }

    public Rect GetVisibleBounds() {
        return TryGetDrawnBounds(out Rect area) ? area : GetGridBounds();
    }

    private bool TryGetDrawnBounds(out Rect area) {
        if (!SpriteOpaqueBounds.TryGetWorldBounds(GetObjectRenderers(), out area)) {
            return false;
        }

        // Крона дерева нависает над чужими клетками и не должна перехватывать клики по ним
        Rect grid = GetGridBounds();
        if (area.width > grid.width + MaxOverhang || area.height > grid.height + MaxOverhang) {
            area = Rect.MinMaxRect(Mathf.Max(area.xMin, grid.xMin), Mathf.Max(area.yMin, grid.yMin),
                Mathf.Min(area.xMax, grid.xMax), Mathf.Min(area.yMax, grid.yMax));
        }

        return true;
    }

    private Rect GetGridBounds() {
        List<Vector3> corners = _gridObject.GetObjectCorners();
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    private IEnumerable<SpriteRenderer> GetObjectRenderers() {
        return GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.GetComponentInParent<PlannedJobView>(true) == null && r.GetComponentInParent<WorkplaceCellView>(true) == null);
    }

    private void OnSearched() {
        RemoveCapability(JobType.Search);
        AllowDestroy();
    }

    private void AllowDestroy() {
        if (_health != null) {
            AddCapability(TryGetComponent(out BreakableDoor _) ? JobType.BreakDoor : JobType.Destroy);
        }
    }

    public override void OnNetworkDespawn() {
        base.OnNetworkDespawn();
        if (IsHost && Data.HasJob) {
            ServiceLocator.Container.Single<ICommandService>().UnregisterJob(JobId);
        }
    }

    public void AddCapability(JobType job) {
        JobCapabilities |= job;
        Data.JobCapabilities |= job;
    }

    public void RemoveCapability(JobType job) {
        JobCapabilities &= ~job;
        Data.JobCapabilities &= ~job;
    }

    public bool CanPerform(JobType job) {
        return (JobCapabilities & job) == job && CurrentJobId == -1;
    }

    public bool CanOrder(JobType job) {
        if (job == JobType.Cancel) {
            return Data.HasJob || TryGetComponent(out BuildingBlueprint blueprint) && blueprint.IsPlaced;
        }

        return !Data.HasJob && (CanPerform(job) || NeedsSearchBefore(job));
    }

    public IEnumerable<Vector2Int> Cells => _gridObject.GetObjectPositions().Select(c => Vector2Int.RoundToInt(c));

    // Предмет за стеной в неразведанной комнате не должен реагировать на мышь. Свой чертёж виден всегда
    public bool IsExplored {
        get {
            if (TryGetComponent(out BuildingBlueprint _)) {
                return true;
            }

            _fog ??= ServiceLocator.Container.Single<IFogOfWarService>();
            _grid ??= ServiceLocator.Container.Single<IGridService>();
            List<Vector2Int> ownCells = Cells.Where(c => !_grid.IsWall((Vector2)c)).ToList();
            return (ownCells.Count > 0 ? ownCells : Cells).Any(_fog.IsOpened);
        }
    }

    // Какую работу инструмент даёт этому предмету: дверь не разбирают, а выламывают, у хлама своя работа для каждого вида
    public JobType GetJobFor(JobType tool) {
        return tool switch {
            JobType.Destroy when CanPerform(JobType.BreakDoor) => JobType.BreakDoor,
            JobType.Clean when CanPerform(JobType.Transport) && TryGetComponent(out GameResources.Resource _) => JobType.Transport,
            JobType.Clean when TryGetComponent(out LootContainer container) && container.IsJunk => JobType.Destroy,
            _ => tool
        };
    }

    // Ломать можно, но сначала предмет надо обыскать: вместе с ним пропали бы находки
    public bool NeedsSearchBefore(JobType job) {
        return job == JobType.Destroy && !Data.HasJob && _health != null && CanPerform(JobType.Search);
    }

    // До предмета не дойти: он дёргается, а рамка краснеет и остаётся красной, пока путь не откроют
    public void ShowUnreachable() {
        if (_refusal == null) {
            _refusal = StartCoroutine(PlayRefusal());
        }
    }

    // Дойдут ли до предмета, знает только хост
    public void SetBlocked(bool isBlocked) {
        if (_isBlocked != isBlocked) {
            SetBlockedClientRpc(isBlocked);
        }
    }

    [ClientRpc]
    private void SetBlockedClientRpc(bool isBlocked) {
        _isBlocked = isBlocked;
        PlannedJob?.SetBlocked(isBlocked);
    }

    private IEnumerator PlayRefusal() {
        Transform view = transform.Find("View");
        Vector3 origin = view != null ? view.localPosition : Vector3.zero;
        for (int i = 0; i < RefusalSteps; i++) {
            if (view != null) {
                int shift = i < RefusalShifts.Length ? RefusalShifts[i] : 0;
                view.localPosition = origin + new Vector3(shift * PixelSize, 0f);
            }

            if (PlannedJob != null) {
                PlannedJob.SetHint(i / 2 % 2 == 0 ? Data.CurrentJob : JobType.None, true);
            }

            yield return new WaitForSecondsRealtime(RefusalStepTime);
        }

        _refusal = null;
        ShowOrderHint(JobType.None);
    }

    public void ShowOrderHint(JobType job) {
        if (PlannedJob != null && _refusal == null) {
            PlannedJob.SetHint(job);
        }
    }

    public void HideOrderHint() {
        ShowOrderHint(JobType.None);
    }

    public void SetPerform(bool isPerforming) {
        if (PerformingAnimator == null || !UseAnimatorWhenPerform) {
            return;
        }

        UpdatePerforming(isPerforming);
        UpdatePerformingClientRpc(isPerforming);
    }
    [ClientRpc]
    private void UpdatePerformingClientRpc(bool isPerforming) {
        UpdatePerforming(isPerforming);
    }

    private void UpdatePerforming(bool isPerforming) {
        _isPerforming = isPerforming;
        if (isPerforming) {
            PerformingAnimator.SetTrigger(Work);
        } else {
            PerformingAnimator?.SetTrigger(Idle);
        }
    }

    public void TrySetJob(JobType job, Race race) {
        TrySetJobServerRpc(job, race);
    }

    [ServerRpc(RequireOwnership = false)]
    public void TrySetJobServerRpc(JobType job, Race race, ServerRpcParams rpc = default) {
        race = NetworkDataHolder.GetRaceOf(rpc, race);
        if (Data.HasJob) {
            return;
        }

        if (NeedsSearchBefore(job)) {
            Data.NextJob = job;
            job = JobType.Search;
        }

        if ((Data.JobCapabilities & job) != job) {
            return; //TODO: update capabilities change
        }

        Data.RacePlacedBy = race;
        Data.CurrentJob = job;
        ChangePlannedJobClientRpc(job, race);
        ServiceLocator.Container.Single<ICommandService>().RegisterJob(JobId, this);
    }

    [ClientRpc]
    private void ChangePlannedJobClientRpc(JobType job, Race race) {
        // Клиент узнаёт о приказе только отсюда
        Data.CurrentJob = job;
        Data.RacePlacedBy = race;
        PlannedJob.SetJob(job);
    }

    // Второй игрок вернулся посреди партии: рамки приказов, обысканное и работающие машины
    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<CommandTarget>("command targets", t => t.Data.HasJob || t._isBlocked || t._isPerforming || t.WasSearched, (writer, target) => target.Write(writer),
            (reader, target) => target.Read(reader));
    }

    private bool WasSearched => _searchable != null && _searchable.Searched;

    private void Write(SharedWriter writer) {
        writer.Write((int)Data.CurrentJob);
        writer.Write((int)Data.RacePlacedBy);
        writer.Write(_isBlocked);
        writer.Write(_isPerforming);
        writer.Write(WasSearched);
    }

    private void Read(SharedReader reader) {
        Data.CurrentJob = (JobType)reader.ReadInt32();
        Data.RacePlacedBy = (Race)reader.ReadInt32();
        _isBlocked = reader.ReadBoolean();
        bool isPerforming = reader.ReadBoolean();
        if (PlannedJob != null) {
            PlannedJob.SetJob(Data.CurrentJob);
            PlannedJob.SetBlocked(_isBlocked);
        }

        if (isPerforming && !_isPerforming && PerformingAnimator != null) {
            UpdatePerforming(true);
        }

        if (reader.ReadBoolean() && !WasSearched) {
            _searchable.EndSearch();
        }
    }

    public void CancelJob() {
        CancelJobServerRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    public void CancelJobServerRpc() {
        Reserved = false;
        Data.CurrentJob = JobType.None;
        Data.NextJob = JobType.None;
        Data.RacePlacedBy = Race.None;
        Data.AssignedSettler = null;
        ChangePlannedJobClientRpc(JobType.None, Race.None);
        ServiceLocator.Container.Single<ICommandService>().UnregisterJob(JobId); //TODO: cache service
    }

    // Приказ конкретному поселенцу: вытесняет прежний приказ на этом объекте. Только на хосте
    public bool TryAssign(JobType job, AI.Settler settler) {
        if ((Data.JobCapabilities & job) != job && !NeedsSearchBefore(job)) {
            return false;
        }

        if (Data.AssignedSettler != null) {
            Data.AssignedSettler.Data.currTarget = null;
        }

        if (Data.HasJob) {
            CancelJob();
        }

        TrySetJob(job, settler.Race);
        Data.AssignedSettler = settler;
        return true;
    }

    //Health
    public void TakeDamage(float damage) {
        _health?.TakeDamage(damage);
    }

    public bool IsDead => _health?.IsDead ?? false;

    public void Die() {
        _health.Die();
    }

    //Search
    public void Search() {
        _searchable.Search();
    }

    public void EndSearch() {
        EndSearchClientRpc();
    }

    [ClientRpc]
    private void EndSearchClientRpc() {
        _searchable.EndSearch();
    }

    public bool Searched => _searchable.Searched;

    //Water
    public void Dry(float amount) {
        _waterLevel.DryServerRpc(amount);
    }

    public void Water(float amount) {
        _waterLevel.ChangeWaterServerRpc(amount);
    }

    public bool EnoughWater => _waterLevel.EnoughWater;

    //Carry

    public Health Health => _health;
    public SearchableObj Searchable => _searchable;
}