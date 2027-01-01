using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Survival {
    // Настроение выбранного поселенца, справа от его панели
    public class MoodView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _value, _speed;

        [SerializeField]
        private WarningLineView _harmSample;

        [SerializeField]
        private GameObject _traitsTitle;

        [SerializeField]
        private ThoughtLineView _thoughtSample;

        [SerializeField]
        private TraitLineView _traitSample;

        private LineList<WarningLineView> _harms;
        private LineList<ThoughtLineView> _thoughts;
        private LineList<TraitLineView> _traits;

        public void Init() {
            _harms = new LineList<WarningLineView>(_harmSample);
            _thoughts = new LineList<ThoughtLineView>(_thoughtSample);
            _traits = new LineList<TraitLineView>(_traitSample);
        }

        public void SetMood(string mood) => _value.text = mood;

        public void SetSpeed(string speed) => _speed.text = speed;

        // Чем место уже навредило
        public void SetHarms(IReadOnlyList<WarningLineData> harms) => _harms.Show(harms, (line, data) => line.SetData(data));

        public void SetThoughts(IReadOnlyList<ThoughtLineData> thoughts) => _thoughts.Show(thoughts, (line, data) => line.SetData(data));

        public void SetTraits(IReadOnlyList<TraitLineData> traits) {
            _traitsTitle.SetActive(traits.Count > 0);
            _traits.Show(traits, (line, data) => line.SetData(data));
        }
    }
}
