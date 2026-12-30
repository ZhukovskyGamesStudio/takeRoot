using System.Linq;
using AI.Node;
using AI.Node.Jobs;
using CodeBase.Services;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Profiling;

namespace AI {
    public class Settler : NetworkBehaviour {
        [SerializeField]
        private Gravestone _gravestonePrefab;

        public static bool GlobalGodmode;
        public static bool Immortal;
        private BTRoot_Settler _root;
        private BTNode _stateBt;
        public NetworkVariable<SettlerData> NetworkData;
        public SettlerData Data => NetworkData.Value;

        public Race Race => Data.names.Race;

        public IMovable Mover;
        public ISearcher Searcher;
        public IPlanter Farmer;
        public IDinamoCharger DinamoCharger;
        public ICareGiver CareGiver;
        public IDestroyer Destroyer;
        public IWaterer Waterer;
        public IResourceCarrier ResourceCarrier;
        public ICrafter Crafter;
        public IBuilder Builder;
        public ITimeMachineCharger TimeMachineCharger;
        public IAttacker Attacker;
        public IResearcher Researcher;

        public WorkerAnimator WorkerAnimator { get; private set; }
        private bool _isInited;

        // Как быстро для него идёт время: в зыби медленнее, и нужды растут не так быстро
        public float TimeRate { get; set; } = 1f;

        private const float AngryStress = 0.6f;
        private const float SadStress = 0.25f;
        private const float HappyLevel = 0.7f;

        protected override void OnNetworkPostSpawn() {
            base.OnNetworkPostSpawn();
            SelfInit();
        }

        private void SelfInit() {
            WorkerAnimator = GetComponentInChildren<WorkerAnimator>();

            Mover = GetComponent<IMovable>();
            Searcher = GetComponent<ISearcher>();
            Farmer = GetComponent<IPlanter>();
            Destroyer = GetComponent<IDestroyer>();
            Waterer = GetComponent<IWaterer>();
            ResourceCarrier = GetComponent<IResourceCarrier>();
            Crafter = GetComponent<ICrafter>();
            CareGiver = GetComponent<ICareGiver>();
            Builder = GetComponent<IBuilder>();
            DinamoCharger = GetComponent<IDinamoCharger>();
            TimeMachineCharger = GetComponent<ITimeMachineCharger>();
            Attacker = GetComponent<IAttacker>();
            Researcher = GetComponent<IResearcher>();

            Mover.Init(WorkerAnimator);
            Searcher.Init(WorkerAnimator);
            Destroyer.Init(WorkerAnimator);
            Waterer.Init(WorkerAnimator);
            Crafter.Init(WorkerAnimator);
            Builder.Init(WorkerAnimator);
            Farmer.Init(WorkerAnimator);
            CareGiver.Init(WorkerAnimator);
            DinamoCharger.Init(WorkerAnimator);
            TimeMachineCharger.Init(WorkerAnimator);
            Attacker.Init(WorkerAnimator);
            Researcher.Init(WorkerAnimator);

            Data.Init();

            if (IsOwner || AdminManager.IsFakeOnline) {
                _root = CreateRootBt();
                _stateBt = CreateStateBt();
            }

            _isInited = true;
        }

        private void Update() {
            if (!_isInited) {
                return;
            }

            SetMood(GetMood());

            if (!IsOwner && !AdminManager.IsFakeOnline) {
                return;
            }

            Profiler.BeginSample("Evaluate Settler Action BT");
            _root?.Evaluate();
            Profiler.EndSample();
            Profiler.BeginSample("Evaluate Settler State change BT");
            _stateBt?.Evaluate();
            Profiler.EndSample();
        }

        private Mood GetMood() {
            Settler_Needs needs = Data.needs.Value;
            if (Data.Condition == SettlerCondition.Breakdown || needs.StressData.Percentage >= AngryStress) {
                return Mood.Angry;
            }

            if (needs.StressData.Percentage >= SadStress || needs.SatietyData.LowSatiety || needs.CareData.LowCare || needs.Energy.IsTired) {
                return Mood.Sad;
            }

            bool isAllGood = needs.SatietyData.Percentage >= HappyLevel && needs.CareData.Percentage >= HappyLevel && needs.Energy.Percentage >= HappyLevel;
            return isAllGood ? Mood.Happy : Mood.Neutral;
        }

        // Рабочее место, а если его загородили — любая свободная клетка рядом с постройкой
        public bool TryGetReachablePlace(Component building, Vector3 workplace, out Vector3 position) {
            position = workplace;
            if (Mover.HasPath(workplace)) {
                return true;
            }

            Vector3? neighbour = building.TryGetComponent(out GridObject grid) ? grid.GetNeighborFreeTile(p => Mover.HasPath(p)) : null;
            position = neighbour ?? workplace;
            return neighbour.HasValue;
        }

        public void SetMood(Mood mood) => WorkerAnimator.SetMood(mood);

        [ServerRpc(RequireOwnership = false)]
        public void SetTacticalServerRpc(bool isTactical) {
            Data.tactical.ClearOrders();
            Data.tactical.IsTactical = isTactical;
            SetTacticalClientRpc(Data.tactical.IsTactical);
            // Приказ может прийти следом в том же кадре, и смена режима не должна его сбросить
            _root?.SyncMode();
        }

        [ClientRpc]
        private void SetTacticalClientRpc(bool isTactical) {
            Data.tactical.IsTactical = isTactical;
        }

        [ServerRpc(RequireOwnership = false)]
        public void SetTacticalValuesServerRpc(Vector3Int tacticalTarget, bool hasPos) {
            StopCurrentOrder();
            Data.tactical.TacticalMovePos = tacticalTarget;
            Data.tactical.HasTacticalMovePos = hasPos;
            SetTacticalValuesClientRpc(tacticalTarget, hasPos);
        }

        [ClientRpc]
        private void SetTacticalValuesClientRpc(Vector3Int tacticalTarget, bool hasPos) {
            Data.tactical.Target = null;
            Data.tactical.TacticalMovePos = tacticalTarget;
            Data.tactical.HasTacticalMovePos = hasPos;
        }

        [ServerRpc(RequireOwnership = false)]
        public void SetTacticalTargetServerRpc(Vector3 pos) {
            StopCurrentOrder();
            SetClosestZombieAsTarget(pos);
            SetTacticalTargetClientRpc(pos);
        }

        // Прямой приказ. job == None — выбрать занятие по самому объекту: чертёж, станция исследований, верстак
        [ServerRpc(RequireOwnership = false)]
        public void GiveOrderServerRpc(NetworkObjectReference targetReference, JobType job) {
            if (!Data.tactical.IsTactical || !targetReference.TryGet(out NetworkObject target)) {
                return;
            }

            StopCurrentOrder();
            foreach (Settler other in ServiceLocator.Container.Single<ISettlersService>().AllSettlers()) {
                if (CanTakeOver(other, target.gameObject)) {
                    other.StopCurrentOrder();
                }
            }

            if (job != JobType.None) {
                CommandTarget commandTarget = target.GetComponent<CommandTarget>();
                if (commandTarget.TryAssign(job, this)) {
                    // Необысканное сначала обыщет, даже если велели разобрать
                    Data.currJob = commandTarget.Data.CurrentJob;
                    Data.currTarget = commandTarget;
                }
            } else if (target.TryGetComponent(out BuildingBlueprint blueprint)) {
                Data.tactical.Blueprint = blueprint;
                blueprint.OrderedTo = this;
            } else if (target.TryGetComponent(out ResearchStation _)) {
                Data.tactical.Work = TacticalWork.Research;
            } else if (target.TryGetComponent(out CraftingStation _)) {
                Data.tactical.Work = TacticalWork.Craft;
            }

            // Занимаем цель сразу, пока её снова не выбрал кто-то из свободных
            _root?.Evaluate();
        }

        // Приказ игрока важнее дел, которые поселенцы выбрали сами. Приказы второго игрока не трогаем
        private bool CanTakeOver(Settler other, GameObject target) {
            if (other == null || other == this || other.Data.Dead || other.Race != Race && other.Data.tactical.IsTactical) {
                return false;
            }

            return other.IsBusyWith(target) || other.Race == Race && other.IsWorkingAt(target);
        }

        private bool IsWorkingAt(GameObject station) {
            return IsSame(Data.targets.ResearchStation, station) || IsSame(Data.targets.CraftingStation, station);
        }

        private bool IsBusyWith(GameObject target) {
            return IsSame(Data.currTarget, target) || IsSame(Data.targets.BuildingBlueprint, target) ||
                   IsSame(Data.buildingTransport.buildingBlueprint, target) || IsGoingToPickUp(target);
        }

        // Унесённое в руках уже не остановить: приказ относится к тому, что осталось лежать
        private bool IsGoingToPickUp(GameObject target) {
            return !Data.storageTransport.isInHands && IsSame(Data.storageTransport.resource, target) ||
                   !Data.buildingTransport.HasResourceInHands && IsSame(Data.buildingTransport.resourceToHaul as Component, target) ||
                   !Data.craftingTransport.HasResourceInHands && IsSame(Data.craftingTransport.resourceToHaul as Component, target);
        }

        private static bool IsSame(Component component, GameObject target) {
            return component != null && component.gameObject == target;
        }

        private void StopCurrentOrder() {
            Data.tactical.ClearOrders();
            _root?.Interrupt();
        }

        [ClientRpc]
        private void SetTacticalTargetClientRpc(Vector3 pos) {
            SetClosestZombieAsTarget(pos);
        }

        private void SetClosestZombieAsTarget(Vector3 pos) {
            var zombie = ActiveObjects<Zombie>.All
                .OrderBy(z => Vector3.SqrMagnitude(z.Position - pos)).FirstOrDefault();
            if (zombie != null) {
                Data.tactical.Target = zombie;
            }
        }

        public void StartBreakdown() {
            Data.needs.Value.StressData.breakdownTimer = 0;
            Data.Condition = SettlerCondition.Breakdown;
        }

        public void EndBreakdown() {
            Data.Condition = SettlerCondition.Neutral;
            Data.needs.Value.StressData.currentStress = Data.needs.Value.StressData.stressAfterBreakdown;
        }

        public void Die(DeathCause cause) {
            if (GlobalGodmode) {
                return;
            }

            // Освобождаем кровать, розетку и работу, иначе они навсегда остались бы за погибшим
            _root?.Interrupt();
            SetAsDead(cause);
            DieClientRpc(cause);
            SpawnTombstone(cause);
        }

        [ClientRpc]
        private void DieClientRpc(DeathCause cause) {
            SetAsDead(cause);
        }

        private void SetAsDead(DeathCause cause) {
            gameObject.SetActive(false);
            Data.Dead = true;
        }

        private void SpawnTombstone(DeathCause cause) {
            Vector2 gravePos = new(Mathf.Round(transform.position.x), Mathf.Round(transform.position.y));
            Gravestone gravestone = ServiceLocator.Container.Single<INetworkService>().InstantiateAndSpawn(_gravestonePrefab, gravePos);
            gravestone.SetData(Data.names.Name, cause);
        }

        public void TeleportToPos(Vector3 pos) {
            transform.position = pos;
            TeleportToPosClientRpc(pos);
        }

        [ClientRpc]
        private void TeleportToPosClientRpc(Vector3 pos) {
            transform.position = pos;
        }

        public void Sleep() {
            Data.needs.Value.Energy.isSleeping = true;
            WorkerAnimator.PlaySleep();
        }

        public void WakeUp() {
            Data.needs.Value.Energy.isSleeping = false;
            WorkerAnimator.ResetToIdle();
        }

        public void StartInteract(Component target) {
            WorkerAnimator.LeanTo(target);
            WorkerAnimator.PlaySearch();
        }

        public void StopInteract() {
            WorkerAnimator.ResetToIdle();
        }

        public void StartReceiveCare() {
            Data.needs.Value.CareData.isTakingCareOf = true;
            WorkerAnimator.PlaySleep();
        }

        public void StopReceivingCare() {
            Data.needs.Value.CareData.isTakingCareOf = false;
            WorkerAnimator.ResetToIdle();
        }

        private BTNode CreateStateBt() {
            BTNode stateBt = new Sequence().AddChild(new Action_HandleNeedsChange(this));

            return stateBt;
        }

        private BTRoot_Settler CreateRootBt() {
            ICommandService commands = ServiceLocator.Container.Single<ICommandService>();
            ICraftingService crafting = ServiceLocator.Container.Single<ICraftingService>();
            IBuildingService building = ServiceLocator.Container.Single<IBuildingService>();
            IResourceManager resources = ServiceLocator.Container.Single<IResourceManager>();
            IFarmingService farming = ServiceLocator.Container.Single<IFarmingService>();
            ITimeScaleService timeScale = ServiceLocator.Container.Single<ITimeScaleService>();
            IResearchService researches = ServiceLocator.Container.Single<IResearchService>();
            BTRoot_Settler root = new(this, commands, crafting, resources, building, farming, timeScale, researches, ServiceLocator.Container.Single<IStorageService>(),
                ServiceLocator.Container.Single<IExplorationService>(), ServiceLocator.Container.Single<IHouseSwitchService>());
            return root;
        }

        //TODO refactor this
        public Vector2Int PosOnGrid => Mover.Cell;

        [ClientRpc]
        public void UpdateNamesDataClientRpc(string settlerName) {
            Data.names.Name = settlerName;
        }

        [ClientRpc]
        public void UpdateNeedsClientRpc(float hp, Settler_EnergyData energy, Settler_SatietyData satiety, Settler_CareData care,
            Settler_StressData stress) {
            Data.needs.Value.Hp = hp;
            Data.needs.Value.Energy = energy;
            Data.needs.Value.SatietyData = satiety;
            Data.needs.Value.CareData = care;
            Data.needs.Value.StressData = stress;
        }

        private void OnEnable() {
            ActiveObjects<Settler>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<Settler>.Remove(this);
        }
    }

    public enum DeathCause {
        Unknown,
        Hunger,
        Care,
        Hp
    }
}