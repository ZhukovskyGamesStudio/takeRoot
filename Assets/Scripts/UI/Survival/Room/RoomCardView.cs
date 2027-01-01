using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct RoomFitData {
        public Sprite Icon;
        public string Text;
        public Color Color;
    }

    // Карточка помещения. Стоит там же, где панели поселенца и предмета: одновременно они не видны
    public class RoomCardView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _title, _place, _temperature, _humidity, _light, _cleanliness, _people;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        private RoomFitView _fitSample;

        [SerializeField]
        private GameObject _reasonsTitle, _humidityReasonsTitle;

        [SerializeField]
        private ThoughtLineView _reasonSample, _humidityReasonSample;

        [SerializeField]
        private TextLineView _noteSample;

        private LineList<RoomFitView> _fits;
        private LineList<ThoughtLineView> _reasons, _humidityReasons;
        private LineList<TextLineView> _notes;

        public void Init(Action onClose) {
            _fits = new LineList<RoomFitView>(_fitSample);
            _reasons = new LineList<ThoughtLineView>(_reasonSample);
            _humidityReasons = new LineList<ThoughtLineView>(_humidityReasonSample);
            _notes = new LineList<TextLineView>(_noteSample);
            _closeButton.onClick.AddListener(() => onClose());
        }

        public void SetTitle(string title, string place) {
            _title.text = title;
            _place.text = place;
            _place.gameObject.SetActive(place.Length > 0);
        }

        public void SetClimate(string temperature, string humidity, string light) {
            _temperature.text = temperature;
            _humidity.text = humidity;
            _light.text = light;
        }

        // null — на улице: её не убирают
        public void SetCleanliness(string cleanliness, Color color) {
            _cleanliness.transform.parent.gameObject.SetActive(cleanliness != null);
            _cleanliness.text = cleanliness;
            _cleanliness.color = color;
        }

        public void SetPeople(string people) => _people.text = people;
        public void SetFits(IReadOnlyList<RoomFitData> fits) => _fits.Show(fits, (line, data) => line.SetData(data));

        public void SetReasons(IReadOnlyList<ThoughtLineData> reasons, IReadOnlyList<ThoughtLineData> humidityReasons) {
            _reasonsTitle.SetActive(reasons.Count > 0);
            _reasons.Show(reasons, (line, data) => line.SetData(data));
            _humidityReasonsTitle.SetActive(humidityReasons.Count > 0);
            _humidityReasons.Show(humidityReasons, (line, data) => line.SetData(data));
        }

        // Особое про это место: логово, аномалия
        public void SetNotes(IReadOnlyList<string> notes) => _notes.Show(notes, (line, text) => line.SetText(text));
    }
}
