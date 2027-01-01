using System.Collections.Generic;
using System.Linq;
using GameResources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Survival {
    // Какая страница справочника рассказывает о том, что под курсором. Один на весь интерфейс и весь мир: сами панели и предметы о справочнике не знают
    public class GuideFinder {
        // Чужая мебель: шкафы, диваны, техника прежних жильцов
        private const string Furniture = "furniture";
        private const float MinVisibleAlpha = 0.05f;

        private readonly GuideBook _book;
        private readonly GuideCatalog _catalog;
        private readonly IAnomalyService _anomalies;
        private readonly IFogOfWarService _fog;
        private readonly Transform _canvas;
        private readonly GuidePickArea _area;
        private readonly List<RaycastResult> _hits = new();
        private readonly List<Component> _components = new();

        public GuideFinder(GuideBook book, GuideCatalog catalog, IAnomalyService anomalies, IFogOfWarService fog, Transform canvas, GuidePickArea area) {
            _book = book;
            _catalog = catalog;
            _anomalies = anomalies;
            _fog = fog;
            _canvas = canvas;
            _area = area;
        }

        public GuidePage Find(Vector2 screenPosition) {
            _hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPosition }, _hits);
            foreach (RaycastResult hit in _hits.Where(h => h.module is GraphicRaycaster && h.gameObject != _area.gameObject)) {
                if (FindInUi(hit.gameObject.transform) is { } page) {
                    return page;
                }

                if (hit.gameObject.TryGetComponent(out Graphic graphic) && graphic.color.a * graphic.canvasRenderer.GetInheritedAlpha() > MinVisibleAlpha) {
                    return null;
                }
            }

            return FindInWorld(Camera.main!.ScreenToWorldPoint(screenPosition));
        }

        // От самого элемента вверх к панели. Где рядом несколько разных картинок, непонятно, о какой спрашивают
        private GuidePage FindInUi(Transform element) {
            for (; element != null && element != _canvas; element = element.parent) {
                if (FindByComponents(element) is { } named) {
                    return named;
                }

                List<GuidePage> pages = element.GetComponentsInChildren<Image>().Where(i => i.enabled && i.sprite != null)
                    .Select(i => _book.FindByKey(i.sprite.name)).Where(p => p != null).Distinct().ToList();
                if (pages.Count > 0) {
                    return pages.Count == 1 ? pages[0] : null;
                }
            }

            return null;
        }

        private GuidePage FindInWorld(Vector2 position) {
            Vector2Int cell = Vector2Int.RoundToInt(position);
            if (!_fog.IsOpened(cell)) {
                return null;
            }

            GuidePage furniture = _book.Get(Furniture);
            List<GuidePage> things = Physics2D.OverlapPointAll(position).Select(c => FindThing(c.transform)).Where(p => p != null).ToList();
            Anomaly anomaly = _anomalies.Get(cell);
            return things.Find(p => p != furniture) ?? FindBySprite(position) ?? (anomaly is { IsKnown: true } ? _book.FindByKey(anomaly.Type.ToString()) : null) ?? things.FirstOrDefault();
        }

        private GuidePage FindThing(Transform thing) {
            if (thing.GetComponentInParent<global::Selectable>() is { } selectable && !selectable.IsVisible) {
                return null;
            }

            if (thing.GetComponentInParent<Resource>() is { } resource) {
                return _book.Get(resource.Type.ToString());
            }

            for (Transform element = thing; element != null; element = element.parent) {
                if (FindByComponents(element) is { } page) {
                    return page;
                }
            }

            if (thing.GetComponentInParent<CommandTarget>() is not { } target || target.Data?.MainInfoData == null) {
                return null;
            }

            return _book.Get(_catalog.FindBuilding(target.Data.MainInfoData) ?? Furniture);
        }

        // Звери, люди и приборы на стенах: щёлкать по ним в игре незачем, но на вид они узнаются
        private GuidePage FindBySprite(Vector2 position) {
            return Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.sprite != null && r.bounds.Contains(new Vector3(position.x, position.y, r.bounds.center.z)))
                .Select(r => _book.FindByKey(r.sprite.name)).FirstOrDefault(p => p != null);
        }

        private GuidePage FindByComponents(Transform element) {
            if (_book.FindByKey(element.name) is { } page) {
                return page;
            }

            element.GetComponents(_components);
            return _components.Where(c => c != null).Select(c => _book.FindByKey(c.GetType().Name)).FirstOrDefault(p => p != null);
        }
    }
}
