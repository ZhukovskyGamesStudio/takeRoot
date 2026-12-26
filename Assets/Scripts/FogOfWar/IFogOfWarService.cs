
    using System;
    using UnityEngine;

    public interface IFogOfWarService : IService {
        public bool IsOpened(Vector2Int cell);

        public bool IsOpened(Vector3Int cell);

        // Стена срезана, когда за неё уже заглянули
        public event Action OnWallsChanged;
        public bool IsWallFull(Vector2Int cell);
    }
