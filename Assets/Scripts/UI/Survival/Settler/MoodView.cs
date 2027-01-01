using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Настроение выбранного поселенца, справа от его панели
    public class MoodView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _value, _state, _speed;

        [SerializeField]
        private Slider _bar;

        [SerializeField]
        private Image _fill;

        [SerializeField]
        private Gradient _gradient;

        [SerializeField]
        private WarningLineView _harmSample;

        [SerializeField]
        private GameObject _needsTitle, _traitsTitle;

        [SerializeField]
        private TextLineView _needSample;

        [SerializeField]
        private ThoughtLineView _thoughtSample;

        [SerializeField]
        private TraitLineView _traitSample;

        private LineList<WarningLineView> _harms;
        private LineList<TextLineView> _needs;
        private LineList<ThoughtLineView> _thoughts;
        private LineList<TraitLineView> _traits;

        public void Init() {
            _harms = new LineList<WarningLineView>(_harmSample);
            _needs = new LineList<TextLineView>(_needSample);
            _thoughts = new LineList<ThoughtLineView>(_thoughtSample);
            _traits = new LineList<TraitLineView>(_traitSample);
        }

        // mood 0…100
        public void SetMood(float mood, string state, Color stateColor) {
            _value.text = Mathf.RoundToInt(mood).ToString();
            _bar.value = mood / 100f;
            _fill.color = _gradient.Evaluate(mood / 100f);
            _state.SetText(state, stateColor);
        }

        public void SetSpeed(string speed) => _speed.text = speed;

        // Чем место уже навредило
        public void SetHarms(IReadOnlyList<WarningLineData> harms) => _harms.Show(harms, (line, data) => line.SetData(data));

        public void SetNeeds(IReadOnlyList<string> needs) {
            _needsTitle.SetActive(needs.Count > 0);
            _needs.Show(needs, (line, text) => line.SetText(text));
        }

        public void SetThoughts(IReadOnlyList<ThoughtLineData> thoughts) => _thoughts.Show(thoughts, (line, data) => line.SetData(data));

        public void SetTraits(IReadOnlyList<TraitLineData> traits) {
            _traitsTitle.SetActive(traits.Count > 0);
            _traits.Show(traits, (line, data) => line.SetData(data));
        }
    }
}
