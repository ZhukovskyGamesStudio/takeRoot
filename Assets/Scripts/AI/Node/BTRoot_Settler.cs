using System.Collections.Generic;
using AI.Behaviors;
using AI.Node;
using AI.Node.Jobs;

namespace AI {
    public class BTRoot_Settler : BTNode {
        private readonly Settler _settler;
        private readonly BTNode _tactical, _nonTactical, _interrupt;
        private bool _wasTactical;

        public List<BTNode> Children => new() { _tactical, _nonTactical };

        public BTRoot_Settler(Settler settler, ICommandService commands, ICraftingService crafting,
            IResourceManager resources, IBuildingService building, IFarmingService farming, ITimeScaleService timeScale,
            IResearchService researches, IStorageService storages, IExplorationService exploration) {
            _settler = settler;
            var nonTactical = new Selector();
            //находится в обычном режиме
            nonTactical
                .AddChild(new Behavior_Death(settler))
                .AddChild(new Behavior_CriticalTired(settler))
                
                .AddChild(new Behavior_Electricity(settler))     
                .AddChild(new Behavior_Water(settler))     
                .AddChild(new Behavior_Energy(settler))         //Идет в кровать
                .AddChild(new Behavior_Care(settler))  
                
                .AddChild(new Jobs(settler, commands, resources))
                .AddChild(new Job_Explore(settler, exploration))
                .AddChild(new Job_HaulToStorage(settler, resources, storages, r => Job_HaulToStorage.IsOrdered(r, settler.Race)))
                .AddChild(new Job_GiveCare(settler))
                
                //зарядка станций
                .AddChild(new Job_ChargeDinamoMachine(settler))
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
            _interrupt = new Action_InterruptAll(settler, resources);
        }

        public override BTNodeState Evaluate() {
            SyncMode();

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
            _interrupt.Evaluate();
            _tactical.Reset();
            _nonTactical.Reset();
        }
    }
}