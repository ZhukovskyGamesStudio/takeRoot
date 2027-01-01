using CodeBase.Services;
using Unity.Netcode;
using UnityEngine;

namespace AI {
    public class ResourceCarrier : NetworkBehaviour, IResourceCarrier {
        [SerializeField]
        private SpriteRenderer _resourceContainer;

        private ResourceType _carried = ResourceType.None;

        public static void RegisterCatchUp(ISharingService sharing) {
            sharing.CatchUpEach<ResourceCarrier>("carried resources", c => c._carried != ResourceType.None, (writer, carrier) => writer.Write((int)carrier._carried),
                (reader, carrier) => carrier.SetSprite((ResourceType)reader.ReadInt32()));
        }

        public void CarryResource(ResourceType type) {
            SetSprite(type);
            CarryResourceClientRpc(type);
        }

        [ClientRpc]
        private void CarryResourceClientRpc(ResourceType type) {
            SetSprite(type);
        }

        private void SetSprite(ResourceType type) {
            _carried = type;
            _resourceContainer.sprite = ServiceLocator.Container.Single<IResourceManager>().GetResourceSpriteNoShadow(type);
        }

        public void DropResource() {
            Empty();
            DropResourceClientRpc();
        }

        [ClientRpc]
        private void DropResourceClientRpc() => Empty();

        private void Empty() {
            _carried = ResourceType.None;
            _resourceContainer.sprite = null;
        }
    }
}