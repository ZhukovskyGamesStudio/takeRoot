using System;
using AYellowpaper.SerializedCollections;
using UnityEngine;

namespace Settlers.Test {
    public class PlannedJobView : MonoBehaviour, IMarkOverObject {
        [SerializeField]
        private Transform _lb, _lt, _rt, _rb;

        [SerializeField]
        private SpriteRenderer _jobIcon;

        [SerializeField]
        private GridObject _grid;

        [SerializeField]
        private AYellowpaper.SerializedCollections.SerializedDictionary<JobType, Sprite> _jobTypeToSprite;

        [SerializeField]
        private Transform _view;

        private const float HintAlpha = 0.5f;
        private static readonly Color RefusalColor = new(1f, 0.35f, 0.3f);
        private const float FramePadding = 2f / 32f;

        private CommandTarget _target;

        private JobType _job, _hint;
        private bool _isRefusal, _isBlocked;
        private SpriteRenderer[] _renderers;

        private void Awake() {
            // У чертежа ссылка в префабе не задана
            if (_grid == null) {
                _grid = GetComponentInParent<GridObject>();
            }

            _lb.localScale = new Vector3(1, -1);
            _rt.localScale = new Vector3(-1, 1);
            _rb.localScale = new Vector3(-1, -1);
            _lt.localScale = new Vector3(1, 1);
            gameObject.transform.position = _grid.transform.position;
        }

        // Рамка прилегает к самому рисунку, а не к клеткам: у многих предметов вокруг него большие пустые поля
        private void FitToObject() {
            if (_target == null) {
                _target = GetComponentInParent<CommandTarget>();
            }

            Rect area = _target.GetVisibleBounds();
            Vector2 corner = _lb.GetComponentInChildren<SpriteRenderer>(true).sprite.bounds.size;
            Vector2 size = Vector2.Max(area.size + Vector2.one * (FramePadding * 2f), corner * 2f);
            Rect frame = new(area.center - size / 2f, size);
            // Центр уголка сдвигаем внутрь, чтобы он не вылезал за рамку
            Vector2 inset = corner / 2f;
            _lb.position = new Vector3(frame.xMin + inset.x, frame.yMin + inset.y);
            _rb.position = new Vector3(frame.xMax - inset.x, frame.yMin + inset.y);
            _rt.position = new Vector3(frame.xMax - inset.x, frame.yMax - inset.y);
            _lt.position = new Vector3(frame.xMin + inset.x, frame.yMax - inset.y);
            _jobIcon.transform.position = frame.center;
        }

        public void SetJob(JobType jobType) {
            _job = jobType;
            Refresh();
        }

        // Приказ отдан, но до предмета пока не дойти
        public void SetBlocked(bool isBlocked) {
            if (_isBlocked != isBlocked) {
                _isBlocked = isBlocked;
                Refresh();
            }
        }

        // Полупрозрачная рамка под курсором: выбранный инструмент сюда применим
        public void SetHint(JobType jobType, bool isRefusal = false) {
            _hint = jobType;
            _isRefusal = isRefusal && jobType != JobType.None;
            Refresh();
        }

        private void Refresh() {
            JobType shown = _hint != JobType.None ? _hint : _job;
            gameObject.SetActive(shown != JobType.None);
            if (shown == JobType.None) {
                return;
            }

            FitToObject();
            _jobIcon.sprite = _jobTypeToSprite.TryGetValue(shown, out Sprite icon) ? icon : null;
            _renderers ??= GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer part in _renderers) {
                Color color = (_isRefusal || _isBlocked && _hint == JobType.None) && part != _jobIcon ? RefusalColor : Color.white;
                color.a = _hint != JobType.None && !_isRefusal ? HintAlpha : 1f;
                part.color = color;
            }
        }
    }
}