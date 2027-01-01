using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ResourcesTable", menuName = "Scriptable Objects/ResourcesTable")]
public class ResourcesTable : ScriptableObject {
    [field: SerializeField]
    public List<MonoBehaviour> ResourceViewPrefabs { get; private set; } = new();

    [field: SerializeField]
    public List<MonoBehaviour> ResourceUiViewPrefabs { get; private set; } = new();

    [field: SerializeField]
    public AYellowpaper.SerializedCollections.SerializedDictionary<ResourceType, Sprite> ResourceIconsDictionary { get; private set; } = new();
}