using System;
using CodeBase.Services;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace GameResources {
    public class Resource : NetworkBehaviour, IResourceSource {
        [SerializeField]
        private ResourceType _resourceType;

        [SerializeField]
        private TextMeshPro _amountText;

        private IResourceManager _resourceManager;
        private GridObject _gridObject;

        [field: SerializeField]
        public int Amount { get; private set; }

        public ResourceType Type => _resourceType;
        public int Reserved { get; set; }
        public int Unreserved => Amount - Reserved;
        public bool IsAvailable => this != null && IsSpawned;
        public CommandTarget CommandTarget { get; private set; }

        private void Awake() {
            CommandTarget = GetComponent<CommandTarget>();
            _gridObject = GetComponent<GridObject>();
        }

        public void Init(int amount) {
            Amount = amount;
            _amountText.text = amount.ToString();
            _resourceManager = ServiceLocator.Container.Single<IResourceManager>();
            UpdateCountClientRpc(Amount);
        }

        public void Add(int amount) {
            Amount += amount;
            _amountText.text = Amount.ToString();
            UpdateCountClientRpc(Amount);
        }

        [ClientRpc]
        private void UpdateCountClientRpc(int amount) {
            Amount = amount;
            _amountText.text = amount.ToString();
        }

        // Вместе с тем, видна ли цифра: у находок из аномалий её нет
        public static void RegisterCatchUp(ISharingService sharing) {
            sharing.CatchUpEach<Resource>("resources", _ => true, (writer, resource) => {
                writer.Write(resource.Amount);
                writer.Write(resource._amountText.enabled);
            }, (reader, resource) => {
                resource.Amount = reader.ReadInt32();
                resource._amountText.text = resource.Amount.ToString();
                resource._amountText.enabled = reader.ReadBoolean();
            });
        }

        public Vector3? GetPickUpPos(IMovable mover) {
            if (mover.HasPath(transform.position)) {
                return transform.position;
            }

            // На предмет поставили постройку: достаём его с соседней клетки
            return _gridObject.GetNeighborFreeTile(pos => mover.HasPath(pos));
        }

        public void PickUp(int amount) {
            Amount -= amount;
            Reserved -= amount;
            _amountText.text = Amount.ToString();
            if (Amount == 0) {
                _resourceManager.DestroyResource(transform.position);
            } else {
                UpdateCountClientRpc(Amount);
            }
        }

        private void OnEnable() {
            ActiveObjects<Resource>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<Resource>.Remove(this);
        }
    }
}