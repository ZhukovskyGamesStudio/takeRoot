using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Окно справочника: слева оглавление с поиском, справа страница
    public class GuideView : MonoBehaviour {
        [field: SerializeField]
        public GuidePickArea PickArea { get; private set; }

        [SerializeField]
        private GameObject _window;

        [field: SerializeField]
        public Button CloseButton { get; private set; }

        [field: SerializeField]
        public Button BackButton { get; private set; }

        [field: SerializeField]
        public Button ForwardButton { get; private set; }

        [field: SerializeField]
        public TMP_InputField Search { get; private set; }

        [SerializeField]
        private GuideRowView _rowSample;

        [SerializeField]
        private ScrollRect _rowsScroll, _pageScroll;

        [SerializeField]
        private TextMeshProUGUI _nothingFound, _title, _text;

        [SerializeField]
        private GuideTextLinks _links;

        [SerializeField]
        private GameObject _pictureFrame;

        [SerializeField]
        private GuidePictureView _pictureSample;

        [SerializeField]
        private GuideGroupView _groupSample;

        private LineList<GuideRowView> _rows;
        private LineList<GuidePictureView> _pictures;
        private LineList<GuideGroupView> _groups;
        private Action<string> _onOpen;

        public bool IsOpen => _window.activeSelf;

        public void Init(Action<string> onOpen) {
            _onOpen = onOpen;
            _rows = new LineList<GuideRowView>(_rowSample);
            _pictures = new LineList<GuidePictureView>(_pictureSample);
            _groups = new LineList<GuideGroupView>(_groupSample);
            _links.OnClick += onOpen;
            SetOpen(false);
        }

        public void SetOpen(bool isOpen) => _window.SetActive(isOpen);

        public void SetRows<T>(IReadOnlyList<T> rows, Action<GuideRowView, T> set) {
            _rows.Show(rows, set);
            _nothingFound.gameObject.SetActive(rows.Count == 0);
        }

        public void ScrollRowsToTop() => _rowsScroll.verticalNormalizedPosition = 1f;

        // Страницу могли открыть ссылкой, и её строка в оглавлении оказалась за краем
        public void ScrollToRow(int index) {
            Canvas.ForceUpdateCanvases();
            float hidden = _rowsScroll.content.rect.height - _rowsScroll.viewport.rect.height;
            if (hidden <= 0f) {
                return;
            }

            RectTransform row = (RectTransform)_rows[index].transform;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_rowsScroll.viewport, row);
            Rect visible = _rowsScroll.viewport.rect;
            if (bounds.min.y < visible.yMin || bounds.max.y > visible.yMax) {
                float shift = (visible.center.y - bounds.center.y) / hidden;
                _rowsScroll.verticalNormalizedPosition = Mathf.Clamp01(_rowsScroll.verticalNormalizedPosition - shift);
            }
        }

        public void SetPage(GuidePage page) {
            _title.text = page.Title;
            _text.text = page.Text;
            _text.gameObject.SetActive(page.Text.Length > 0);
            _pictureFrame.SetActive(page.Pictures.Count > 0);
            _pictures.Show(page.Pictures, (view, sprite) => view.SetSprite(sprite));
            _groups.Show(page.Groups, (view, group) => view.SetData(group, _onOpen));
            LayoutRebuilder.ForceRebuildLayoutImmediate(_pageScroll.content);
            _pageScroll.verticalNormalizedPosition = 1f;
        }
    }
}
