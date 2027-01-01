using System;

namespace LevelGeneration {
    // Вертикальная грань на стене: у торца рядом с проёмом и там, где встречаются обои двух комнат
    [Serializable]
    public class WallpaperEdges {
        public Wallpaper Left, Right, Both;

        public Wallpaper Get(bool isLeft, bool isRight) => isLeft && isRight ? Both : isLeft ? Left : isRight ? Right : null;
    }
}
