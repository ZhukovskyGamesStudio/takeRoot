using System.Collections.Generic;
using CodeBase.Services;
using Settlers.Test;
using Unity.Netcode;
using UnityEngine;

public class CommandTarget : NetworkBehaviour {
    private static readonly int Work = Animator.StringToHash("Work");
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
    }

    // Пока предмет не обыскан, ломать его нельзя: вместе с ним пропали бы находки
    private void OnSearched() {
        RemoveCapability(JobType.Search);
        AllowDestroy();
    }

    private void AllowDestroy() {
        if (_health != null) {
            AddCapability(JobType.Destroy);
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

        return !Data.HasJob && CanPerform(job);
    }

    public void ShowOrderHint(JobType job) {
        if (PlannedJob != null) {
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
    public void TrySetJobServerRpc(JobType job, Race race) {
        if (Data.HasJob) {
            return;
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
        PlannedJob.SetJob(job);
    }

    public void CancelJob() {
        CancelJobServerRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    public void CancelJobServerRpc() {
        Reserved = false;
        Data.CurrentJob = JobType.None;
        Data.RacePlacedBy = Race.None;
        Data.AssignedSettler = null;
        ChangePlannedJobClientRpc(JobType.None, Race.None);
        ServiceLocator.Container.Single<ICommandService>().UnregisterJob(JobId); //TODO: cache service
    }

    // Приказ конкретному поселенцу: вытесняет прежний приказ на этом объекте. Только на хосте
    public bool TryAssign(JobType job, AI.Settler settler) {
        if ((Data.JobCapabilities & job) != job) {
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