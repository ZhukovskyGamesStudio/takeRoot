using System.Linq;
using AI.Node;
using CodeBase.Services;
using Survival;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Profiling;

namespace AI {
    public class Settler : NetworkBehaviour, IInhabitant, IVisitor {
        [SerializeField]
        private Gravestone _gravestonePrefab;

        public static bool GlobalGodmode;
        public static bool Immortal;
        private ISettlerBrain _root;
        private BTNode _stateBt;
        public NetworkVariable<SettlerData> NetworkData;
        public SettlerData Data => NetworkData.Value;

        // Пришёл к дому и ждёт, примут ли его. Своим становится, когда хост снимет отметку
        private readonly NetworkVariable<bool> _isGuest = new();
        public bool IsGuest => _isGuest.Value;
        Settler IVisitor.Settler => this;

        // Куда гость идёт и где стоит. Знает только хост
        public Vector2Int? VisitPlace { get; set; }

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

        // Лицо меняется по тем же ступеням, что и настроение
        private const float AngryMood = 15f, SadMood = 35f, HappyMood = 70f;
        private ISettlerSpirit _mood;

        // Все части на месте, поселенец живёт
        public bool IsReady => _isInited;

        // До появления в сети переменная ещё не пишется, её ставит OnNetworkSpawn
        private bool _comesAsGuest;

        public void ComeAsGuest() => _comesAsGuest = true;
        public void StopBeingGuest() => _isGuest.Value = false;

        public override void OnNetworkSpawn() {
            base.OnNetworkSpawn();
            if (_comesAsGuest) {
                _isGuest.Value = true;
            }

            _isGuest.OnValueChanged += OnGuestChanged;
            Enlist();
        }

        public override void OnNetworkDespawn() {
            _isGuest.OnValueChanged -= OnGuestChanged;
            base.OnNetworkDespawn();
        }

        private void OnGuestChanged(bool was, bool isGuest) => Enlist();

        private void Enlist() {
            Leave();
            if (!isActiveAndEnabled) {
                return;
            }

            if (IsGuest) {
                ActiveObjects<IVisitor>.Add(this);
            } else {
                ActiveObjects<Settler>.Add(this);
            }
        }

        private void Leave() {
            ActiveObjects<Settler>.Remove(this);
            ActiveObjects<IVisitor>.Remove(this);
        }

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

            if (IsOwner || DevFlags.IsFakeOnline) {
                ISettlerBrainFactory brains = ServiceLocator.Container.Single<ISettlerBrainFactory>();
                _root = brains.CreateBrain(this);
                _stateBt = brains.CreateNeeds(this);
            }

            _isInited = true;
        }

        private void Update() {
            if (!_isInited) {
                return;
            }

            SetMood(GetFace());

            if (!IsOwner && !DevFlags.IsFakeOnline) {
                return;
            }

            Profiler.BeginSample("Evaluate Settler Action BT");
            _root?.Evaluate();
            Profiler.EndSample();
            if (IsGuest) {
                return;
            }

            Profiler.BeginSample("Evaluate Settler State change BT");
            _stateBt?.Evaluate();
            Profiler.EndSample();
        }

        private Mood GetFace() {
            _mood ??= ServiceLocator.Container.Single<ISettlerSpirit>();
            float mood = _mood.GetMood(this);
            if (Data.Condition == SettlerCondition.Breakdown || mood < AngryMood) {
                return Mood.Angry;
            }

            return mood < SadMood ? Mood.Sad : mood > HappyMood ? Mood.Happy : Mood.Neutral;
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
            if (Data.Dead || !Data.tactical.IsTactical || !targetReference.TryGet(out NetworkObject target)) {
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

        public void Die(DeathCause cause) {
            if (GlobalGodmode) {
                return;
            }

            // Освобождаем кровать, розетку и работу, иначе они навсегда остались бы за погибшим
            _root?.Interrupt();
            SetAsDead();
            DieClientRpc(cause);
            SpawnTombstone(cause);
            ServiceLocator.Container.Single<Survival.IPopulationService>()?.ReportDeath(this, cause);
        }

        [ClientRpc]
        private void DieClientRpc(DeathCause cause) {
            if (IsServer) {
                return;
            }

            SetAsDead();
            ServiceLocator.Container.Single<Survival.IPopulationService>()?.ReportDeath(this, cause);
        }

        private void SetAsDead() {
            gameObject.SetActive(false);
            Data.Dead = true;
        }

        // Погибшие остаются в сети выключенными, и вернувшийся игрок получает их снова живыми. Без новостей: это давно случилось
        public static void RegisterCatchUp(ISharingService sharing) {
            sharing.CatchUpEach<Settler>("dead settlers", s => s.Data.Dead, (_, _) => { }, (_, settler) => settler.SetAsDead());
        }

        private void SpawnTombstone(DeathCause cause) {
            Vector2 gravePos = new(Mathf.Round(transform.position.x), Mathf.Round(transform.position.y));
            Gravestone gravestone = ServiceLocator.Container.Single<INetworkService>().InstantiateAndSpawn(_gravestonePrefab, gravePos);
            gravestone.SetData(Data.names.Name, cause);
        }

        public void TeleportToPos(Vector3 pos) => Mover.Place(pos);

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

        //TODO refactor this
        public Vector2Int PosOnGrid => Mover.Cell;

        Vector2 IInhabitant.Position => transform.position;
        bool IInhabitant.IsDead => Data.Dead;

        // Имя вернётся второму игроку вместе с остальным состоянием, см. SettlerSharing
        [ServerRpc(RequireOwnership = false)]
        public void RenameServerRpc(string settlerName) {
            if (!string.IsNullOrWhiteSpace(settlerName)) {
                Data.names.Name = settlerName;
            }
        }

        private void OnEnable() => Enlist();
        private void OnDisable() => Leave();
    }

    public enum DeathCause {
        Unknown,
        Hunger,
        Care,
        Hp,
        Cold,
        Overheat,
        Rust
    }
}