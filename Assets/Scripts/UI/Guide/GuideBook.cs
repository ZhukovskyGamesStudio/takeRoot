using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Survival {
    // Все страницы справочника по порядку, поиск по ним и ссылки между ними
    public class GuideBook {
        // Сюда сами попадают постройки и ресурсы, о которых в файле не написали
        private const string Buildings = "buildings", Resources = "resources";

        private static readonly Regex _link = new(@"\[\[([\w-]+)(?:\|([^\]]+))?\]\]");

        private readonly GuideConfig _config;
        private readonly SurvivalUiConfig _icons;
        private readonly GuideCatalog _catalog;
        private readonly GuideValues _values;
        private readonly string _linkColor;
        private readonly Dictionary<string, GuidePage> _pages = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GuidePage> _byKey = new(StringComparer.OrdinalIgnoreCase);

        // Ключ bear_* открывает страницу любым кадром медведя
        private readonly List<(string prefix, GuidePage page)> _families = new();

        public List<GuideSection> Sections { get; } = new();

        public GuideBook(GuideConfig config, SurvivalUiConfig icons, GuideCatalog catalog, GuideValues values) {
            _config = config;
            _icons = icons;
            _catalog = catalog;
            _values = values;
            _linkColor = ColorUtility.ToHtmlStringRGB(icons.Cold);
            Load();
        }

        // Язык меняют только в меню, на открытой партии страницы уже не меняются
        private void Load() {
            Dictionary<string, List<string>> links = new();
            Dictionary<(bool, string), GuideText.Entry> english = Localization.Current == Language.English
                ? GuideText.Parse(_config.English.text).ToDictionary(e => (e.IsSection, e.Id))
                : new Dictionary<(bool, string), GuideText.Entry>();
            foreach (GuideText.Entry entry in GuideText.Parse(_config.Russian.text)) {
                GuideText.Entry translation = english.GetValueOrDefault((entry.IsSection, entry.Id), entry);
                if (entry.IsSection) {
                    Sections.Add(new GuideSection { Id = entry.Id, Title = translation.Title });
                    continue;
                }

                GuidePage page = AddPage(Sections[^1], entry.Id);
                page.Title = translation.Title ?? entry.Title;
                page.Text = translation.Text;
                page.Keys.AddRange(entry.Keys);
                page.Pictures.AddRange(entry.Pictures.Select(FindPicture).Where(p => p != null));
                links[page.Id] = entry.Links;
            }

            AddForgotten(Buildings, _catalog.BuildingIds);
            AddForgotten(Resources, _catalog.ResourceIds);
            foreach (GuidePage page in _pages.Values) {
                _catalog.Complete(page);
                page.Title = Capitalize(Localization.Get(page.Title));
                foreach (string key in page.Keys) {
                    if (key.EndsWith("*")) {
                        _families.Add((key.TrimEnd('*'), page));
                    } else {
                        _byKey.TryAdd(key, page);
                    }
                }
            }

            foreach (GuidePage page in _pages.Values) {
                page.Text = Localization.ToFont(SetLinks(_values.Fill(page.Text)));
                AddLinks(page, links.GetValueOrDefault(page.Id));
            }
        }

        public GuidePage Get(string id) => id == null ? null : _pages.GetValueOrDefault(id);

        // По имени спрайта, объекта или компонента. Не по id страницы: Health есть у каждого шкафа
        public GuidePage FindByKey(string key) {
            return _byKey.GetValueOrDefault(key) ?? _families.Find(f => key.StartsWith(f.prefix, StringComparison.OrdinalIgnoreCase)).page;
        }

        // Сначала совпавшие в заголовке, потом в тексте
        public List<GuidePage> Search(string query) {
            List<GuidePage> pages = Sections.SelectMany(s => s.Pages).ToList();
            bool Has(string text) => text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            return pages.Where(p => Has(p.Title)).Concat(pages.Where(p => !Has(p.Title) && Has(StripTags(p.Text)))).ToList();
        }

        private static string StripTags(string text) => Regex.Replace(text, "<[^>]+>", string.Empty);

        private void AddForgotten(string sectionId, IEnumerable<string> ids) {
            GuideSection section = Sections.Find(s => s.Id == sectionId);
            foreach (string id in ids.Where(id => !_pages.ContainsKey(id)).ToList()) {
                AddPage(section, id);
            }
        }

        private GuidePage AddPage(GuideSection section, string id) {
            GuidePage page = new() { Id = id, Section = section };
            section.Pages.Add(page);
            _pages.Add(id, page);
            return page;
        }

        private Sprite FindPicture(string name) {
            Sprite picture = _config.GetPicture(name);
            if (picture == null) {
                picture = _icons.GetIcon(name);
            }

            if (picture == null) {
                Debug.LogError($"Guide: no picture {name}");
            }

            return picture;
        }

        private string SetLinks(string text) => _link.Replace(text, match => {
            GuidePage page = Get(match.Groups[1].Value);
            if (page == null) {
                Debug.LogError($"Guide: no page {match.Value}");
                return match.Groups[2].Value;
            }

            return $"<link=\"{page.Id}\"><color=#{_linkColor}><u>{(match.Groups[2].Success ? match.Groups[2].Value : page.Title)}</u></color></link>";
        });

        private void AddLinks(GuidePage page, List<string> ids) {
            if (ids == null || ids.Count == 0) {
                return;
            }

            GuideGroup group = new() { Title = Localization.Get("Смотрите также") };
            foreach (GuidePage other in ids.Select(Get)) {
                if (other == null) {
                    Debug.LogError($"Guide: a broken link at {page.Id}");
                    continue;
                }

                group.Items.Add(new GuideItem { PageId = other.Id, Icon = other.Pictures.FirstOrDefault(), Text = other.Title });
            }

            page.Groups.Add(group);
        }

        private static string Capitalize(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0]) + text.Substring(1);
    }
}
