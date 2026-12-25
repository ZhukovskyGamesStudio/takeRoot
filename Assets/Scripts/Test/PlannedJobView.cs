using System;
using System.Collections.Generic;
using System.Linq;
using AYellowpaper.SerializedCollections;
using UnityEngine;

namespace Settlers.Test {
    public class PlannedJobView : MonoBehaviour {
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

        private JobType _job, _hint;
        private SpriteRenderer[] _renderers;

        private void Awake() {
            // У чертежа ссылка в префабе не задана
            if (_grid == null) {
                _grid = GetComponentInParent<GridObject>();
            }

            List<Vector3> corners = _grid.GetObjectCorners();
            // Центр уголка сдвигаем внутрь, чтобы рамка не вылезала за клетку
            Vector2 inset = _lb.GetComponentInChildren<SpriteRenderer>(true).sprite.bounds.extents;
            _lb.transform.position = new Vector3(corners[0].x + inset.x, corners[0].y + inset.y);
            _rb.transform.position = new Vector3(corners[1].x - inset.x, corners[1].y + inset.y);
            _rt.transform.position = new Vector3(corners[2].x - inset.x, corners[2].y - inset.y);
            _lt.transform.position = new Vector3(corners[3].x + inset.x, corners[3].y - inset.y);
            _lb.localScale = new Vector3(1, -1);
            _rt.localScale = new Vector3(-1, 1);
            _rb.localScale = new Vector3(-1, -1);
            _lt.localScale = new Vector3(1, 1);
            _jobIcon.transform.position = _grid.GetObjectCenter();
            gameObject.transform.position = _grid.transform.position;
        }

        public void SetJob(JobType jobType) {
            _job = jobType;
            Refresh();
        }

        // Полупрозрачная рамка под курсором: выбранный инструмент сюда применим
        public void SetHint(JobType jobType) {
            _hint = jobType;
            Refresh();
        }

        private void Refresh() {
            JobType shown = _hint != JobType.None ? _hint : _job;
            gameObject.SetActive(shown != JobType.None);
            if (shown == JobType.None) {
                return;
            }

            _jobIcon.sprite = _jobTypeToSprite.TryGetValue(shown, out Sprite icon) ? icon : null;
            _renderers ??= GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer part in _renderers) {
                Color color = part.color;
                color.a = _hint != JobType.None ? HintAlpha : 1f;
                part.color = color;
            }
        }
    }
}