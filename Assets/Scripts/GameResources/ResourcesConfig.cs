using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameResources {
    [CreateAssetMenu(fileName = "ResourcesConfig", menuName = "GameResources/ResourcesConfig")]
    public class ResourcesConfig : ScriptableObject {
        public List<Resource> ResourcesPrefabs;
        public AYellowpaper.SerializedCollections.SerializedDictionary<ResourceType, int> ResourceWeights;

        [Tooltip("Что выпадает из каждого обысканного предмета")]
        public List<ResourceAmountRange> SearchLoot;

        public int TotalWeight => ResourceWeights.Select(r => r.Value).Sum();
    }

    [Serializable]
    public class ResourceAmountRange {
        public ResourceType Type;

        [Min(1)]
        public int Min = 1, Max = 1;
    }
}