using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Survival {
    public struct GoalData {
        // Чья цель: растений, роботов. У общей нет
        public Sprite RaceIcon;
        public string Title, Hint;
        public List<GoalStepData> Steps;

        // Показывает место цели. null — места нет
        public Action OnClick;
    }

    public class GoalView : MonoBehaviour, IPointerClickHandler {
        [SerializeField]
        private Image _raceIcon;

        [SerializeField]
        private TextMeshProUGUI _title;

        [SerializeField]
        private HintTarget _hint;

        [SerializeField]
        private GoalStepView _stepSample;

        private LineList<GoalStepView> _steps;
        private Action _onClick;

        public void SetData(GoalData data) {
            _steps ??= new LineList<GoalStepView>(_stepSample);
            _onClick = data.OnClick;
            _raceIcon.sprite = data.RaceIcon;
            _raceIcon.gameObject.SetActive(data.RaceIcon != null);
            _title.text = data.Title;
            _hint.Set(data.Hint);
            _steps.Show(data.Steps, (view, step) => view.SetData(step));
        }

        public void OnPointerClick(PointerEventData eventData) => _onClick?.Invoke();
    }
}
