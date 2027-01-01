using System;
using GameResources;

namespace AI.Node.Jobs {
    public class Job_HaulToStorage : Selector {
        public Job_HaulToStorage(Settler settler, IResourceManager resources, IStorageService storages, Func<Resource, bool> isSuitable)
            : this(settler, resources, storages, isSuitable, new Action_FindResourceToStore(settler, resources, storages, isSuitable)) {
        }

        private Job_HaulToStorage(Settler settler, IResourceManager resources, IStorageService storages, Func<Resource, bool> isSuitable, BTNode find) {
            ConditionalAction moveToResource = new ConditionalAction()
                .Do(new Action_MoveToPos(settler))
                .While(() => IsStillNeeded(settler.Data.storageTransport, storages));

            AddChild(new Sequence()
                .AddChild(find)
                .AddChild(moveToResource)
                .AddChild(new Action_PickUpResourceToStore(settler))
                .AddChild(new Action_GatherToStore(settler, resources, isSuitable))
                .AddChild(new Action_CarryToStorage(settler, storages))
                .AddChild(new Action_StoreInStorage(settler)));
            AddChild(new Action_ClearHaulToStorage(settler, resources));
        }

        // Переложить из ящика в ящик: туда, где разрешено, или туда, где важнее
        public static Job_HaulToStorage CreateSorting(Settler settler, IResourceManager resources, IStorageService storages, Func<Resource, bool> isSuitable) {
            return new Job_HaulToStorage(settler, resources, storages, isSuitable, new Action_FindMisplacedResource(settler, storages));
        }

        // Пока шли за вещью, игрок мог перенастроить ящики
        private static bool IsStillNeeded(Settler_TransportToStorage data, IStorageService storages) {
            if (!data.storage || data.resource is not { IsAvailable: true }) {
                return false;
            }

            return data.resource is StoredResource stored ? storages.IsWorthMoving(data.reservedType, stored.Storage, data.storage) : data.storage.Accepts(data.reservedType);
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
