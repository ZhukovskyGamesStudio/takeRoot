using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    public class DialogPresenter : IDisposable {
        private readonly IDialogService _service;
        private readonly SurvivalDialogView _prefab;
        private readonly Transform _root;
        private SurvivalDialogView _view;

        public DialogPresenter(IDialogService service, SurvivalDialogView prefab, Transform root) {
            _service = service;
            _prefab = prefab;
            _root = root;
            _service.Shown += Show;
            _service.Closed += Hide;
        }

        public void Dispose() {
            _service.Shown -= Show;
            _service.Closed -= Hide;
        }

        private void Show(SurvivalDialog dialog) {
            _view = Object.Instantiate(_prefab, _root);
            _view.Show(dialog, _service.Choose);
        }

        private void Hide() {
            Object.Destroy(_view.gameObject);
        }
    }
}
