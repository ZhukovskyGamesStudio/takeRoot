using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[CreateAssetMenu(fileName = "BuildingRecipeConfig", menuName = "Scriptable Objects/BuildingRecipeConfig", order = 0)]
public class BuildingRecipeConfig : ScriptableObject {
    public MainInfoData mainInfo;

    public CommandTarget BuildingPrefab;

    public Vector2Int Footprint;
    public int Hp;

    public int RequiredBuildPoints;

    [Header("Normal Values")]
    public BuildingCategory BuildingCategory;

    public AYellowpaper.SerializedCollections.SerializedDictionary<ResourceType, int> Ingridients;
    
    public Research RequiredResearch;
    public bool IsHumanBuilding;

    // Названия повторяются: «телевизор» есть и у людей, и вместо отдыха поселенцы собирали чужую тумбу. Имя ассета у каждого своё
    public static BuildingRecipeConfig Find(IEnumerable<BuildingRecipeConfig> configs, string key) {
        List<BuildingRecipeConfig> all = configs.ToList();
        return all.Find(c => c.name == key) ?? all.Where(c => c.mainInfo.Name == key).OrderBy(c => c.IsHumanBuilding).First();
    }
}