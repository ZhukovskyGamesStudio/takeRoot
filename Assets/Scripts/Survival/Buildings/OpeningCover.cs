using System.Linq;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Занавес в проёме и утепление окна: держат тепло в комнате. Проём остаётся проходимым
    [DefaultExecutionOrder(-10)]
    public class OpeningCover : MonoBehaviour, IPlacementRule {
        // На волос ближе к камере, чем окно и наличник: рисунки тех же размеров закрывают их ровно
        private const float OverWindow = -0.271f, OverDoorFrame = -0.26f;

        [SerializeField]
        private bool _isForWindow;

        [SerializeField]
        [Range(0f, 1f)]
        private float _insulation = 0.85f;

        [SerializeField]
        [Tooltip("Проём в две клетки, арка в три и проём в боковой стене. У окна — только первый")]
        private Sprite _narrow, _wide, _side;

        [SerializeField]
        private SpriteRenderer _view;

        private RectInt _area;
        private bool _isPlaced;

        private static IOpeningService Openings => ServiceLocator.Container.Single<IOpeningService>();

        public bool TryFit(Vector2Int cell, out RectInt area) => Openings.TryFind(cell, _isForWindow, out area) && !Openings.IsCovered(area) && (_isForWindow || IsPassable(area));

        // В проёме с целой дверью занавес повесить некуда
        private static bool IsPassable(RectInt area) {
            IGridService grid = ServiceLocator.Container.Single<IGridService>();
            return area.GetCells().All(c => !grid.IsOccupiedPos(c.x, c.y));
        }

        public Sprite GetView(RectInt area, out Vector3 offset) {
            Sprite sprite = area.width == 1 ? _side : area.width > 2 && !_isForWindow ? _wide : _narrow;
            // Рисунок шире проёма на косяки, его середина стоит на середине проёма
            float left = (area.width - sprite.rect.width / sprite.pixelsPerUnit) / 2f - 0.5f + sprite.pivot.x / sprite.pixelsPerUnit;
            offset = new Vector3(Mathf.Round(left * 32f) / 32f, area.width == 1 ? -0.5f : _isForWindow ? OverWindow : OverDoorFrame);
            return sprite;
        }

        // Раньше CommandTarget: тот подгоняет зону клика под рисунок. В Awake места ещё нет, сеть ставит объект позже
        private void Start() {
            Vector2Int cell = Vector2Int.RoundToInt(transform.position);
            if (!Openings.TryFind(cell, _isForWindow, out _area)) {
                return;
            }

            _isPlaced = true;
            GetComponent<GridObject>().MultiplyGridOffset = _area.size - Vector2Int.one;
            _view.sprite = GetView(_area, out Vector3 offset);
            _view.transform.localPosition = offset;
            if (_area.width > 1) {
                gameObject.AddComponent<WallDecor>().Init(_area.width, null);
            }

            Openings.Cover(_area, _insulation);
        }

        private void OnDestroy() {
            if (_isPlaced && gameObject.scene.isLoaded) {
                Openings.Uncover(_area);
            }
        }
    }
}
