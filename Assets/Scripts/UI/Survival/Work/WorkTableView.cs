using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Таблица приоритетов: строки — поселенцы, столбцы — виды работ
    public class WorkTableView : MonoBehaviour {
        [SerializeField]
        private WorkColumnView _columnSample;

        [SerializeField]
        private WorkRowView _rowSample;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        private ScrollRect _scroll;

        private LineList<WorkColumnView> _columns;
        private LineList<WorkRowView> _rows;
        private RectTransform _rect;
        private float _maxHeight;

        public void Init(IReadOnlyList<WorkColumnData> columns, Action<int, int> onColumnClick, Action onClose) {
            _columns = new LineList<WorkColumnView>(_columnSample);
            _rows = new LineList<WorkRowView>(_rowSample);
            _rect = (RectTransform)transform;
            _maxHeight = _rect.rect.height;
            _closeButton.onClick.AddListener(() => onClose());
            int index = 0;
            _columns.Show(columns, (view, data) => view.Init(data, index++, onColumnClick));
        }

        public void ScrollToTop() => _scroll.verticalNormalizedPosition = 1f;

        // Клик по клетке: строка, столбец и шаг, +1 или -1. Клик по имени выбирает поселенца
        public void SetRows(IReadOnlyList<WorkRowData> rows, Action<int, int, int> onCellClick, Action<int> onNameClick) {
            int index = 0;
            _rows.Show(rows, (view, data) => view.SetData(data, index++, onCellClick, onNameClick));
            FitHeight();
        }

        // Таблица не выше своих строк, под ними не остаётся пустоты
        private void FitHeight() {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
            float empty = _scroll.viewport.rect.height - _scroll.content.rect.height;
            float height = Mathf.Min(_maxHeight, _rect.rect.height - empty);
            if (!Mathf.Approximately(height, _rect.rect.height)) {
                _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
        }
    }
}
