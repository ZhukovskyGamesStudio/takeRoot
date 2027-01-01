using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    public class DialogPresenter : IDisposable {
        private readonly IDialogService _service;
        private readonly INetworkService _network;
        private readonly IPartnerService _partner;
        private readonly SurvivalDialogView _prefab;
        private readonly Transform _root;
        private SurvivalDialogView _view;

        public DialogPresenter(IDialogService service, INetworkService network, IPartnerService partner, SurvivalDialogView prefab, Transform root) {
            _service = service;
            _network = network;
            _partner = partner;
            _prefab = prefab;
            _root = root;
            _service.Shown += Show;
            _service.Closed += Hide;
            _service.AnswersChanged += ShowAnswers;
            _partner.Returned += ShowAgain;
        }

        public void Dispose() {
            _service.Shown -= Show;
            _service.Closed -= Hide;
            _service.AnswersChanged -= ShowAnswers;
            _partner.Returned -= ShowAgain;
        }

        private void Show(SurvivalDialog dialog) {
            _view = Object.Instantiate(_prefab, _root);
            _view.Show(dialog, _partner.HasPartner && !dialog.IsPersonal, _service.Choose);
            ShowAnswers();
        }

        // Открытый вопрос снова решают вдвоём, и окно теперь с ответом второго игрока
        private void ShowAgain() {
            if (_view != null) {
                Hide();
                Show(_service.Current);
            }
        }

        private void ShowAnswers() {
            SurvivalDialog dialog = _service.Current;
            if (_view == null || dialog == null || dialog.IsPersonal) {
                return;
            }

            Race mine = _network.MyRace.Value;
            _view.ShowAnswers(_service.GetAnswer(mine), GetStatus(dialog, _service.GetAnswer(mine.GetOther())));
        }

        private Phrase GetStatus(SurvivalDialog dialog, int? other) {
            if (!_partner.HasPartner) {
                return string.Empty;
            }

            return other.HasValue ? Phrase.Of("второй игрок выбрал: {0}", dialog.Answers[other.Value]) : "решаете вдвоём, ответ нужен одинаковый";
        }

        private void Hide() {
            if (_view != null) {
                Object.Destroy(_view.gameObject);
                _view = null;
            }
        }
    }
}
