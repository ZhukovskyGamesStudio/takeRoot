
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    public interface IFogOfWarService : IService {
        public bool IsOpened(Vector2Int cell);

        public bool IsOpened(Vector3Int cell);

        // Разведана ли клетка этой расой, кем бы сейчас ни играли
        public bool IsExplored(Race race, Vector2Int cell);

        // Стена срезана, когда за неё уже заглянули
        public event Action OnWallsChanged;
        public bool IsWallFull(Vector2Int cell);

        // На стену повесили или сняли с неё что-то новое
        public void RefreshDecors();

        // Крыши, под которые сейчас не видно
        public IEnumerable<Rect> OpaqueRoofs { get; }

    // Подвалы, куда ещё не заглядывали: поверх них нарисована земля
    public IEnumerable<Rect> ClosedBasements { get; }
    }
