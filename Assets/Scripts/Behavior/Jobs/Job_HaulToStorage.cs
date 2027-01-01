using System;
using GameResources;

namespace AI.Node.Jobs {
    public class Job_HaulToStorage : Selector {
        public Job_HaulToStorage(Settler settler, IResourceManager resources, IStorageService storages, Func<Resource, bool> isSuitable) {
            ConditionalAction moveToResource = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => settler.Data.storageTransport.storage && settler.Data.storageTransport.resource);
            ConditionalAction moveToStorage = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => settler.Data.storageTransport.storage);

            AddChild(new Sequence()
                .AddChild(new Action_FindResourceToStore(settler, resources, storages, isSuitable))
                .AddChild(moveToResource)
                .AddChild(new Action_PickUpResourceToStore(settler))
                .AddChild(new Action_GatherToStore(settler, resources, isSuitable))
                .AddChild(moveToStorage)
                .AddChild(new Action_StoreInStorage(settler)));
            AddChild(new Action_ClearHaulToStorage(settler, resources));
        }

        // Игрок пометил предмет инструментом «перенести»
        public static bool IsOrdered(Resource resource, Race race) {
            CommandTargetData data = resource.CommandTarget.Data;
            return data.CurrentJob == JobType.Transport && data.RacePlacedBy == race && !data.Reserved;
        }

        // Поселенец под прямым управлением получил приказ отнести именно этот предмет
        public static bool IsAssignedTo(Resource resource, Settler settler) {
            CommandTargetData data = resource.CommandTarget.Data;
            return data.CurrentJob == JobType.Transport && data.AssignedSettler == settler;
        }
    }
}
