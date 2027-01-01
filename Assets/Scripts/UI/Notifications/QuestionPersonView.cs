using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // О ком вопрос: портрет, кто это, сколько ещё ждёт и какой у него характер
    public class QuestionPersonView : MonoBehaviour {
        // Пиксели рисунка остаются квадратными
        private const float PixelScale = 2f;

        [SerializeField]
        private Image _portrait;

        [SerializeField]
        private TextMeshProUGUI _text, _time;

        [SerializeField]
        private TraitLineView _markSample;

        private Question _question;
        private GameClock _clock;

        public void SetData(Question question, PopulationConfig population, SurvivalUiConfig config, GameClock clock) {
            gameObject.SetActive(true);
            _question = question;
            _clock = clock;
            Sprite portrait = population.Species.First(s => s.Subrace.ToString() == question.Portrait).Portrait;
            _portrait.sprite = portrait;
            _portrait.rectTransform.sizeDelta = portrait.rect.size * PixelScale;
            _text.SetLocalized(question.Text);
            new LineList<TraitLineView>(_markSample).Show(question.Marks, (line, mark) => line.SetData(new TraitLineData { Icon = config.GetIcon(mark.Icon), Name = mark.Name, Effect = mark.Hint }));
            Update();
        }

        private void Update() => _time.SetLocalized("ждёт ещё {0} ч", Mathf.Max(1, Mathf.CeilToInt(_question.Deadline - _clock.Hours)));
    }
}
