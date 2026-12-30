using TMPro;
using UnityEngine;

namespace Survival {
    public struct GoalStepData {
        public string Text;
        public bool IsDone;
    }

    public class GoalStepView : MonoBehaviour {
        private const float DoneAlpha = 0.55f;

        [SerializeField]
        private GameObject _tick;

        [SerializeField]
        private TextMeshProUGUI _text;

        public void SetData(GoalStepData data) {
            _tick.SetActive(data.IsDone);
            _text.text = data.Text;
            _text.alpha = data.IsDone ? DoneAlpha : 1f;
        }
    }
}
