using System.Linq;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survival {
    // Витрина: склад только для артефактов, сами они видны на полке. Силу артефакта на витрине считает сервис аномалий
    [RequireComponent(typeof(Storage))]
    public class ArtifactShowcase : MonoBehaviour, IStorageFilter {
        [SerializeField]
        private SpriteRenderer _view;

        [SerializeField]
        [Tooltip("Где стоят артефакты относительно рисунка витрины")]
        private Vector2[] _places;

        private Storage _storage;
        private SpriteRenderer[] _items;
        private ResourcesTable _table;

        public static bool IsArtifact(ResourceType type) => type is ResourceType.Artifact or >= ResourceType.ArtifactEmber and <= ResourceType.ArtifactCalm;

        public StoragePriority DefaultPriority => StoragePriority.Raised;
        public bool Accepts(ResourceType type) => IsArtifact(type);

        private void Awake() {
            _storage = GetComponent<Storage>();
            _table = ServiceLocator.Container.Single<IConfigsProvider>().Get<ResourcesTable>();
            _items = _places.Select(CreateItem).ToArray();
            // Витрина и артефакты стоят в глубине как одна вещь: поселенец перед ней закрывает и то и другое
            _view.gameObject.AddComponent<SortingGroup>().sortingOrder = _view.sortingOrder;
        }

        private void Update() {
            for (int i = 0; i < _items.Length; i++) {
                ResourceData slot = i < _storage.StorageData.Resources.Count ? _storage.StorageData.Resources[i] : null;
                bool isShown = slot != null && slot.Amount > 0;
                _items[i].enabled = isShown;
                if (isShown) {
                    _items[i].sprite = _table.ResourceIconsDictionary[slot.ResourceType];
                }
            }
        }

        private SpriteRenderer CreateItem(Vector2 place) {
            SpriteRenderer item = new GameObject("Artifact").AddComponent<SpriteRenderer>();
            item.transform.SetParent(_view.transform, false);
            item.transform.localPosition = place;
            item.sharedMaterial = _view.sharedMaterial;
            item.sortingLayerID = _view.sortingLayerID;
            item.sortingOrder = _view.sortingOrder + 1;
            return item;
        }
    }
}
