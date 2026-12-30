using System.Collections.Generic;
using AI.Behaviors;
using AI.Node;
using AI.Node.Jobs;

namespace AI {
    public class BTRoot_Settler : BTNode {
        private readonly Settler _settler;
        private readonly BTNode _tactical, _nonTactical, _needs, _death, _interrupt;
        private readonly NeedsWatcher _watcher;
        private readonly Survival.Behavior_Shelter _shelter;
        private bool _isHiding;
        private bool _isServingNeeds;
        private bool _wasTactical;

        public List<BTNode> Children => new() { _needs, _tactical, _nonTactical };

        public BTRoot_Settler(Settler settler, ICommandService commands, ICraftingService crafting,
            IResourceManager resources, IBuildingService building, IFarmingService farming, ITimeScaleService timeScale,
            IResearchService researches, IStorageService storages, IExplorationService exploration, IHouseSwitchService switches) {
            _settler = settler;
            var nonTactical = new Selector();
            //находится в обычном режиме
            nonTactical
                
                .AddChild(new Jobs(settler, commands, resources))
                .AddChild(new Job_Explore(settler, exploration))
                .AddChild(new Job_FlipSwitches(settler, switches))
                .AddChild(new Job_HaulToStorage(settler, resources, storages, r => Job_HaulToStorage.IsOrdered(r, settler.Race)))
                
                //зарядка станций
                .AddChild(new Job_ChargeDinamoMachine(settler))
                .AddChild(new Job_FillCooler(settler))
                .AddChild(new Job_ChargeTimeMachine(settler, timeScale))
                
                .AddChild(new Job_Research(settler, researches))
                .AddChild(new Job_Craft(settler, crafting))
                
                //фермерство
                .AddChild(new Job_Harvest(settler,farming))
                .AddChild(new Job_Plant(settler,farming))
                .AddChild(new Job_WaterPlant(settler,farming))
                
                .AddChild(new Job_Build(settler, building))
                .AddChild(new Job_HaulResourceForCrafting(settler, crafting, resources))
                .AddChild(new Job_HaulResourceForBuilding(settler, building, resources))
                .AddChild(new Job_HaulToStorage(settler, resources, storages, r => !r.CommandTarget.Data.Reserved))
                .AddChild(new Behavior_Idle(settler));

            //находится в тактическом режиме
            _tactical = new Behavior_Tactical(settler, resources, storages, building, crafting, researches);
            _nonTactical = nonTactical;
            _death = new Behavior_Death(settler);
            // Сначала еда: пока поселенец спит или ждёт ухода, голод его не ждёт
            _needs = new Selector()
                .AddChild(new Behavior_Electricity(settler))
                .AddChild(new Behavior_Water(settler))
                .AddChild(new Behavior_Energy(settler))         //Идет в кровать
                .AddChild(new Behavior_CriticalTired(settler))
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

            return _state = _wasTactical ? _tactical.Evaluate() : _nonTactical.Evaluate();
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
            _nonTactical.Reset();
        }
    }
}