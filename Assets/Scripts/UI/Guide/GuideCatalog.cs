using System;
using System.Collections.Generic;
using System.Linq;
using GameResources;
using Settlers.Crafting;
using UnityEngine;

namespace Survival {
    // Страницы о постройках и ресурсах дописывают себя сами: цена, рецепты и исследования берутся из настроек
    public class GuideCatalog {
        private const string RecipeSuffix = "RecipeConfig";

        private readonly List<BuildingRecipeConfig> _buildings;
        private readonly List<FarmingPlantConfig> _plants;
        private readonly Dictionary<ResourceType, Sprite> _icons;
        private readonly List<ResearchData> _researches;
        private readonly List<(BuildingRecipeConfig station, CraftingRecipeConfig recipe)> _recipes = new();

        public IEnumerable<string> BuildingIds => _buildings.Select(GetId);
        public IEnumerable<string> ResourceIds => _icons.Keys.Select(t => t.ToString());

        public GuideCatalog(IConfigsProvider configs) {
            _buildings = configs.GetAll<BuildingRecipeConfig>().Where(b => !b.IsHumanBuilding && b.mainInfo != null && b.BuildingPrefab != null).ToList();
            _plants = configs.GetAll<FarmingPlantConfig>();
            _researches = configs.Get<ResearchConfig>().Researches;
            List<Resource> prefabs = configs.Get<ResourcesConfig>().ResourcesPrefabs;
            _icons = configs.Get<ResourcesTable>().ResourceIconsDictionary
                .Where(p => p.Value != null && p.Key != ResourceType.None && prefabs.Any(r => r != null && r.Type == p.Key)).ToDictionary(p => p.Key, p => p.Value);
            foreach (BuildingRecipeConfig building in _buildings) {
                if (building.BuildingPrefab.TryGetComponent(out CraftingStation station) && station.StationData.AvailableCraftingRecipes != null) {
                    _recipes.AddRange(station.StationData.AvailableCraftingRecipes.Where(r => r != null).Select(r => (building, r)));
                }
            }
        }

        // Дописывает страницу, если она о постройке или ресурсе
        public void Complete(GuidePage page) {
            if (_buildings.Find(b => GetId(b) == page.Id) is { } building) {
                Complete(page, building);
            } else if (Enum.TryParse(page.Id, out ResourceType type) && _icons.ContainsKey(type)) {
                Complete(page, type);
            }
        }

        private void Complete(GuidePage page, BuildingRecipeConfig building) {
            page.Title ??= building.mainInfo.Name;
            AddIcon(page, building.mainInfo.Icon);
            AddGroup(page, "Стоимость", building.Ingridients.Select(p => CreateItem(p.Key, p.Value)));
            AddGroup(page, "Здесь делают", _recipes.Where(r => r.station == building).Select(r => CreateItem(r.recipe.ResultingResource)));
            string facts = Localization.Get("Занимает клеток: {0} на {1}", building.Footprint.x, building.Footprint.y);
            if (_researches.Find(r => r.Id == building.RequiredResearch) is { } research) {
                facts += "\n" + Localization.Get("Исследование: {0}", research.DisplayName);
            }

            page.Text = page.Text.Length > 0 ? $"{page.Text}\n\n{facts}" : facts;
        }

        private void Complete(GuidePage page, ResourceType type) {
            page.Title ??= type.GetNameKey();
            AddIcon(page, _icons[type]);
            foreach ((BuildingRecipeConfig station, CraftingRecipeConfig recipe) in _recipes.Where(r => r.recipe.ResultingResource.ResourceType == type)) {
                GuideGroup group = AddGroup(page, recipe.ResultingResource.Amount > 1 ? Localization.Get("Как сделать {0} шт.", recipe.ResultingResource.Amount) : "Как сделать",
                    recipe.RequiredResources.Select(CreateItem));
                group?.Items.Add(CreateItem(station));
            }

            foreach (FarmingPlantConfig plant in _plants.Where(p => p.DropOnHarvest.Any(d => d.type == type && type != ResourceType.Seeds))) {
                AddGroup(page, "Урожай с одного куста", plant.DropOnHarvest.Select(d => CreateItem(d.type, d.amount)));
            }

            AddGroup(page, "Что из этого делают", _recipes.Where(r => r.recipe.RequiredResources.Any(i => i.ResourceType == type)).Select(r => CreateItem(r.recipe.ResultingResource)));
            AddGroup(page, "Для каких построек", _buildings.Where(b => b.Ingridients.ContainsKey(type)).Select(CreateItem));
        }

        private static void AddIcon(GuidePage page, Sprite icon) {
            if (icon == null) {
                return;
            }

            page.Keys.Add(icon.name);
            if (page.Pictures.Count == 0) {
                page.Pictures.Add(icon);
            }
        }

        private static GuideGroup AddGroup(GuidePage page, string title, IEnumerable<GuideItem> items) {
            GuideGroup group = new() { Title = Localization.Get(title) };
            group.Items.AddRange(items);
            if (group.Items.Count == 0) {
                return null;
            }

            page.Groups.Add(group);
            return group;
        }

        private GuideItem CreateItem(ResourceData resource) => CreateItem(resource.ResourceType, resource.Amount);

        private GuideItem CreateItem(ResourceType type, int amount) => new() {
            PageId = type.ToString(), Icon = _icons.GetValueOrDefault(type), Text = amount > 1 ? $"{Localization.Get(type.GetNameKey())}: {amount}" : Localization.Get(type.GetNameKey())
        };

        private static GuideItem CreateItem(BuildingRecipeConfig building) => new() {
            PageId = GetId(building), Icon = building.mainInfo.Icon, Text = Localization.Get(building.mainInfo.Name)
        };

        // StoveRecipeConfig — страница Stove
        private static string GetId(BuildingRecipeConfig building) => building.name.Replace(RecipeSuffix, string.Empty);

        public string FindBuilding(MainInfoData info) => _buildings.Find(b => b.mainInfo == info) is { } building ? GetId(building) : null;
    }
}
