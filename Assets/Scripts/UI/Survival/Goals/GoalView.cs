using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct GoalData {
        // Чья цель: растений, роботов. У общей нет
        public Sprite RaceIcon;
        public string Title;
        public bool IsDone;
    }

    public class GoalView : MonoBehaviour {
        private const float DoneAlpha = 0.7f;

        [SerializeField]
        private Image _raceIcon;

        [SerializeField]
        private TextMeshProUGUI _title;

        [SerializeField]
        private GameObject _tick;

        public void SetData(GoalData data) {
            _raceIcon.sprite = data.RaceIcon;
            _raceIcon.gameObject.SetActive(data.RaceIcon != null);
            _title.text = data.Title;
            _title.alpha = data.IsDone ? DoneAlpha : 1f;
            _tick.SetActive(data.IsDone);
        }
    }
}
