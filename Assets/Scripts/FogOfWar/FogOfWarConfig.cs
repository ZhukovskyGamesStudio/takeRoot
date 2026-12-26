using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(fileName = "FogOfWarConfig", menuName = "Scriptable Objects/FogOfWarConfig", order = 0)]
public class FogOfWarConfig : ScriptableObject {
    [field: SerializeField]
    public Material FogMaterial { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Отметка на клетке, которую приказали исследовать")]
    public SpriteRenderer ExploreMarkPrefab { get; private set; }

    [field: SerializeField]
    [Min(1)]
    public int ViewRadius { get; private set; }
    
    [field: SerializeField]
    [Min(0)]
    public int UpdateFogCooldown { get; private set; }

    [field: SerializeField]
    [field: Tooltip("Целая стена и её срезанная версия, через которую видно клетки за ней")]
    public List<WallTilePair> WallTiles { get; private set; }

    public RectInt FogRect = new RectInt(-10, -10, 110, 110);
}

[Serializable]
public class WallTilePair {
    public TileBase Full, Cutted;
}