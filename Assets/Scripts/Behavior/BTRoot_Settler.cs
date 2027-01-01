using System.Collections.Generic;
using System.Linq;
using AI.Behaviors;
using AI.Node;
using AI.Node.Jobs;
using CodeBase.Services;
using Survival;

namespace AI {
    public class BTRoot_Settler : BTNode, ISettlerBrain {
        private readonly Settler _settler;
        private readonly IComfortService _comfort;
        private readonly WorkSelector _works;
        private readonly BTNode _tactical, _needs, _death, _interrupt, _leisure, _breakdown, _visit;
        private readonly Behavior_SeekComfort _seekComfort;
        private readonly NeedsWatcher _watcher;
        private readonly Survival.Behavior_Shelter _shelter;
        private bool _isServingNeeds, _isBrokenDown, _isHiding;
        private bool _wasTactical;

        public List<BTNode> Children => new() { _seekComfort, _needs, _breakdown, _tactical, _works, _leisure };

        public BTRoot_Settler(Settler settler, ICommandService commands, ICraftingService crafting,
            IResourceManager resources, IBuildingService building, IFarmingService farming, ITimeScaleService timeScale,
            IResearchService researches, IStorageService storages, IExplorationService exploration, IHouseSwitchService switches) {
            _settler = settler;
            _comfort = ServiceLocator.Container.Single<IComfortService>();
            _works = CreateWorks(settler, commands, crafting, resources, building, farming, timeScale, researches, storages, exploration, switches);
            _leisure = new Behavior_Leisure(settler, _comfort);
            _breakdown = new Behavior_Breakdown(settler);
            _seekComfort = new Behavior_SeekComfort(settler, _comfort, ServiceLocator.Container.Single<IHealthService>(), ServiceLocator.Container.Single<IConfigsProvider>().Get<MoodConfig>(), () => _watcher.IsParched());

            //находится в тактическом режиме
            _tactical = new Behavior_Tactical(settler, resources, storages, building, crafting, researches);
            _death = new Behavior_Death(settler);
            _visit = new Behavior_Visit(settler);
            // Сначала еда: пока поселенец спит или ждёт ухода, голод его не ждёт
            _needs = new Selector()
                .AddChild(new Behavior_Electricity(settler))
                .AddChild(new Behavior_Water(settler))
                .AddChild(new Behavior_Energy(settler, _comfort))
                .AddChild(new Behavior_Care(settler))
                .AddChild(new Job_GiveCare(settler));
            _watcher = new NeedsWatcher(settler);
            _shelter = new Survival.Behavior_Shelter(settler);
            _interrupt = new Action_InterruptAll(settler, resources);
        }

        public override BTNodeState Evaluate() {
            SyncMode();
            _death.Evaluate();
            if (_settler.Data.Dead) {
                return _state = BTNodeState.Failure;
            }

            if (_settler.IsGuest) {
                return _state = _visit.Evaluate();
            }

            // Спасаются раньше, чем едят и работают
            bool isHiding = _shelter.ShouldHide();
            if (isHiding != _isHiding) {
                Interrupt();
                _shelter.Reset();
                _isHiding = isHiding;
            }

            if (_isHiding) {
                return _state = _shelter.Evaluate();
            }

            // Холод и дождь не ждут, пока поселенец выспится. Но короткий приказ игрока он сначала выполнит
            if (!_watcher.HasDirectOrder() && _seekComfort.ShouldStart()) {
                Interrupt();
                _seekComfort.Begin();
            }

            if (_seekComfort.IsActive && _seekComfort.Evaluate() == BTNodeState.Running) {
                return _state = BTNodeState.Running;
            }

            // Работа может длиться бесконечно, поэтому нужды проверяем поверх неё, а не после
            if (_watcher.ShouldServe(_isServingNeeds)) {
                Interrupt();
                _isServingNeeds = true;
            }

            if (_isServingNeeds) {
                BTNodeState served = _needs.Evaluate();
                if (served == BTNodeState.Running) {
                    return _state = BTNodeState.Running;
                }

                _isServingNeeds = false;
                if (served == BTNodeState.Failure) {
                    _watcher.Postpone();
                }
            }

            // На срыв приказы не действуют
            if (_settler.Data.Condition == SettlerCondition.Breakdown) {
                if (!_isBrokenDown) {
                    Interrupt();
                    _isBrokenDown = true;
                }

                return _state = _breakdown.Evaluate();
            }

            if (_isBrokenDown) {
                _isBrokenDown = false;
                _breakdown.Reset();
            }

            return _state = _wasTactical ? _tactical.Evaluate() : LiveFreely();
        }

        private BTNodeState LiveFreely() {
            if (_works.Evaluate() != BTNodeState.Running) {
                return _leisure.Evaluate();
            }

            // Нашлось дело: прогулка и болтовня подождут
            _leisure.Reset();
            return BTNodeState.Running;
        }

        // Порядок строк важен при равных приоритетах. Чужие дела добавляются через IWorkPriorityService.AddWork
        private WorkSelector CreateWorks(Settler settler, ICommandService commands, ICraftingService crafting,
            IResourceManager resources, IBuildingService building, IFarmingService farming, ITimeScaleService timeScale,
            IResearchService researches, IStorageService storages, IExplorationService exploration, IHouseSwitchService switches) {
            IReadOnlyList<ExtraWork> extraWorks = ServiceLocator.Container.Single<IWorkPriorityService>().ExtraWorks;
            WorkSelector works = new WorkSelector(settler, () => commands.GetJob(t => Action_FindJob.CanDo(settler, t)) != null || extraWorks.Any(w => w.HasOrder?.Invoke(settler) == true), Interrupt)
                // Напарник уже ждёт у стола: без пары он только теряет время, поэтому к нему идут раньше приказов
                .Add(WorkType.Orders, new Job_Research(settler, researches, true))
                .Add(WorkType.Orders, new Jobs(settler, commands, resources))
                .Add(WorkType.Orders, new Job_Explore(settler, exploration))
                .Add(WorkType.Orders, new Job_FlipSwitches(settler, switches))
                .Add(WorkType.Orders, new Job_HaulToStorage(settler, resources, storages, r => Job_HaulToStorage.IsOrdered(r, settler.Race)))
                .Add(WorkType.Utilities, new Job_ChargeDinamoMachine(settler), true, () => DinamoMachine.IsBlackout)
                .Add(WorkType.Utilities, new Job_FillCooler(settler), isUrgent: () => Cooler.IsAnyDry)
                .Add(WorkType.Utilities, new Job_ChargeTimeMachine(settler, timeScale), true);
            foreach (ExtraWork extra in extraWorks) {
                works.Add(extra.Type, extra.Create(settler), isUrgent: extra.IsUrgent);
            }

            return works.Add(WorkType.Research, new Job_Research(settler, researches))
                .Add(WorkType.Craft, new Job_Craft(settler, crafting), true)
                .Add(WorkType.Farm, new Job_Harvest(settler, farming))
                .Add(WorkType.Farm, new Job_Plant(settler, farming))
                .Add(WorkType.Farm, new Job_WaterPlant(settler, farming))
                .Add(WorkType.Build, new Job_Build(settler, building))
                .Add(WorkType.Craft, new Job_HaulResourceForCrafting(settler, crafting, resources))
                .Add(WorkType.Build, new Job_HaulResourceForBuilding(settler, building, resources))
                .Add(WorkType.Haul, new Job_HaulToStorage(settler, resources, storages, r => !r.CommandTarget.Data.Reserved))
                .Add(WorkType.Haul, Job_HaulToStorage.CreateSorting(settler, resources, storages, r => !r.CommandTarget.Data.Reserved));
        }

        public void SyncMode() {
            bool isTactical = _settler.Data.tactical.IsTactical;
            if (isTactical != _wasTactical) {
                _wasTactical = isTactical;
                Interrupt();
            }
        }

        // Бросить текущее дело: новый приказ или переключение режима
        public void Interrupt() {
            _isServingNeeds = false;
            _interrupt.Evaluate();
            _needs.Reset();
            _tactical.Reset();
            _works.Reset();
            _leisure.Reset();
            _seekComfort.Reset();
            _breakdown.Reset();
        }
    }
}