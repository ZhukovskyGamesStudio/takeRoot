using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Справочник открывается кнопкой в меню или Alt+кликом по предмету. Он только у того, кто его открыл, и игру не останавливает
    public class GuidePresenter : IUpdatable {
        private const string LastPageKey = "GuidePage";
        private const int BackButton = 3, ForwardButton = 4;

        private readonly GuideView _view;
        private readonly GuideBook _book;
        private readonly GuideFinder _finder;
        private readonly IInputService _input;
        private readonly IUpdateService _update;

        private readonly List<GuidePage> _history = new();
        private readonly HashSet<string> _openSections = new();
        private int _current = -1;

        private GuidePage Page => _current >= 0 ? _history[_current] : null;
        private string Query => _view.Search.text.Trim();

        public GuidePresenter(GuideView view, GuideBook book, GuideFinder finder, IInputService input, IUpdateService update) {
            _view = view;
            _book = book;
            _finder = finder;
            _input = input;
            _update = update;
            _view.Init(Show);
            _view.PickArea.gameObject.SetActive(false);
            _view.PickArea.OnClick += Pick;
            _view.CloseButton.onClick.AddListener(Close);
            _view.BackButton.onClick.AddListener(() => Step(-1));
            _view.ForwardButton.onClick.AddListener(() => Step(1));
            _view.Search.onValueChanged.AddListener(_ => {
                ShowRows();
                _view.ScrollRowsToTop();
            });
            _update.Register(this);
        }

        // Там, где читали в прошлый раз
        public void Open() => Show(Page?.Id ?? PlayerPrefs.GetString(LastPageKey));

        private void Show(string id) {
            GuidePage page = _book.Get(id) ?? _book.Sections[0].Pages[0];
            if (page != Page) {
                _history.RemoveRange(_current + 1, _history.Count - _current - 1);
                _history.Add(page);
                _current++;
            }

            ShowPage();
        }

        private void Step(int step) {
            if (_current + step >= 0 && _current + step < _history.Count) {
                _current += step;
                ShowPage();
            }
        }

        private void ShowPage() {
            PlayerPrefs.SetString(LastPageKey, Page.Id);
            _view.SetOpen(true);
            _view.BackButton.interactable = _current > 0;
            _view.ForwardButton.interactable = _current < _history.Count - 1;
            _openSections.Add(Page.Section.Id);
            int selected = ShowRows();
            if (selected >= 0 && Query.Length == 0) {
                _view.ScrollToRow(selected);
            }

            _view.SetPage(Page);
        }

        // Возвращает строку открытой страницы, её нет в свёрнутом разделе
        private int ShowRows() {
            List<(GuideSection section, GuidePage page)> rows = new();
            bool isSearching = Query.Length > 0;
            if (isSearching) {
                _book.Search(Query).ForEach(p => rows.Add((null, p)));
            } else {
                foreach (GuideSection section in _book.Sections) {
                    rows.Add((section, null));
                    if (_openSections.Contains(section.Id)) {
                        section.Pages.ForEach(p => rows.Add((null, p)));
                    }
                }
            }

            _view.SetRows(rows, (view, row) => {
                if (row.section != null) {
                    view.SetSection(row.section.Title, _openSections.Contains(row.section.Id), () => Toggle(row.section));
                } else {
                    view.SetTopic(row.page.Title, row.page == Page, () => Show(row.page.Id));
                }
            });
            return rows.FindIndex(r => r.page != null && r.page == Page);
        }

        private void Toggle(GuideSection section) {
            if (!_openSections.Remove(section.Id)) {
                _openSections.Add(section.Id);
            }

            ShowRows();
        }

        private void Pick(Vector2 screenPosition) {
            if (_finder.Find(screenPosition) is { } page) {
                Show(page.Id);
            }
        }

        private void Close() => _view.SetOpen(false);

        public void Update() {
            bool isPicking = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (_view.PickArea.gameObject.activeSelf != isPicking) {
                _view.PickArea.gameObject.SetActive(isPicking);
            }

            if (!_view.IsOpen) {
                return;
            }

            if (_input.GetKeyDown(KeyCode.Escape)) {
                Close();
            } else if (Input.GetMouseButtonDown(BackButton) || isPicking && Input.GetKeyDown(KeyCode.LeftArrow)) {
                Step(-1);
            } else if (Input.GetMouseButtonDown(ForwardButton) || isPicking && Input.GetKeyDown(KeyCode.RightArrow)) {
                Step(1);
            }
        }

        public void Dispose() {
            _update.Unregister(this);
        }
    }
}
