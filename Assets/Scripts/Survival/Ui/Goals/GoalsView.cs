using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Текущие цели под погодой. Заголовок сворачивает список
    public class GoalsView : MonoBehaviour {
        [SerializeField]
        private Button _header;

        [SerializeField]
        private TextMeshProUGUI _title;

        [SerializeField]
        private Image _arrow;

        [SerializeField]
        private Sprite _upIcon, _downIcon;

        [SerializeField]
        private GoalView _goalSample;

        private LineList<GoalView> _goals;

        public void Init(Action onToggle) {
            _goals = new LineList<GoalView>(_goalSample);
            _header.onClick.AddListener(() => onToggle());
        }

        public void SetGoals(string title, bool isOpen, IReadOnlyList<GoalData> goals) {
            _title.text = title;
            _arrow.sprite = isOpen ? _upIcon : _downIcon;
            _goals.Show(goals, (view, data) => view.SetData(data));
        }
    }
}
