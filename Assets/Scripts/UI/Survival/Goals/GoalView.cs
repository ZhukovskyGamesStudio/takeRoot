using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct GoalData {
        // Чья цель: растений, роботов. У общей нет
        public Sprite RaceIcon;
        public string Title;
        public List<GoalStepData> Steps;
    }

    public class GoalView : MonoBehaviour {
        [SerializeField]
        private Image _raceIcon;

        [SerializeField]
        private TextMeshProUGUI _title;

        [SerializeField]
        private GoalStepView _stepSample;

        private LineList<GoalStepView> _steps;

        public void SetData(GoalData data) {
            _steps ??= new LineList<GoalStepView>(_stepSample);
            _raceIcon.sprite = data.RaceIcon;
            _raceIcon.gameObject.SetActive(data.RaceIcon != null);
            _title.text = data.Title;
            _steps.Show(data.Steps, (view, step) => view.SetData(step));
        }
    }
}
