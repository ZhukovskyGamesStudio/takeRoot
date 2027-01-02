using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Отделка дома и цвета его мебели. Основа для будущих хозяев: у каждого будет свой стиль.
    // Чего в стиле нет, то выглядит как на исходном префабе или тайле
    [CreateAssetMenu(fileName = "HouseStyle", menuName = "Scriptable Objects/HouseStyle", order = 0)]
    public class HouseStyle : ScriptableObject {
        [SerializeField]
        [Tooltip("Обои во всех комнатах, для которых ниже нет своих")]
        private Wallpaper _wallpaper;

        [SerializeField]
        private AYellowpaper.SerializedCollections.SerializedDictionary<RoomType, Wallpaper> _roomWallpapers = new();

        [field: SerializeField]
        [field: Tooltip("Из чего выбирать обои каждой квартире. Пусто — те, что выше, во всех одинаковые")]
        public WallFinishes WallFinishes { get; private set; }

        [SerializeField]
        private TileBase _floor;

        [SerializeField]
        private AYellowpaper.SerializedCollections.SerializedDictionary<RoomType, TileBase> _roomFloors = new();

        [SerializeField]
        [Tooltip("Рисунок вместо того, что стоит на префабе. Размер и точка опоры должны совпадать")]
        private AYellowpaper.SerializedCollections.SerializedDictionary<FurnitureType, Sprite> _furniture = new();

        [SerializeField]
        private AYellowpaper.SerializedCollections.SerializedDictionary<WallItemType, Sprite> _wallItems = new();

        [field: SerializeField]
        [field: Tooltip("Отделка стен снаружи. Без неё — кирпич")]
        public Wallpaper Facade { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Отделка дома, который стоит к нам торцом. Пусто — такая же, как у фасада")]
        public Wallpaper EndFacade { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Двадцать кусков черепицы в том же порядке, что и red_roof_1..20, и двенадцать поношенных")]
        public List<Sprite> Roof { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Двускатная крыша у сараев. У частных домов она всегда, у остальных построек плоская")]
        public bool HasPitchedRoof { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Шатровая крыша старых кирпичных домов. Какой дом под ней, а какой под плоской, решает PitchedRoofs")]
        public HipRoof HipRoof { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Пусто — балконы из общего конфига")]
        public List<Balcony> Balconies { get; private set; }

        [field: SerializeField]
        public Sprite Canopy { get; private set; }

        [field: SerializeField]
        public FenceSprites Fence { get; private set; }

        [field: SerializeField]
        public Sprite OpenCurtains { get; private set; }

        [field: SerializeField]
        public Sprite ClosedCurtains { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Лист плоской крыши с парапетом. Пусто — рубероид без парапета, общий для всех построек")]
        public Texture2D FlatRoof { get; private set; }

        [field: SerializeField]
        [field: Range(0f, 1f)]
        [field: Tooltip("Доля окон со старыми деревянными рамами. Видно снаружи на верхних этажах")]
        public float OldWindows { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Некрашеная стена: потёки под окнами и крышей, до пяти этажей ещё и газовая труба по фасаду")]
        public bool IsWeathered { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Когда построен дом с подъездами: от этого зависят полы")]
        public HouseAge Age { get; private set; }

        // Туалет отделан так же, как ванная
        private static RoomType GetFinish(RoomType room) => room == RoomType.Toilet ? RoomType.Bathroom : room;

        public Wallpaper GetWallpaper(RoomType room) => _roomWallpapers.TryGetValue(GetFinish(room), out Wallpaper wallpaper) ? wallpaper : _wallpaper;

        public TileBase GetFloor(RoomType room) => _roomFloors.TryGetValue(GetFinish(room), out TileBase floor) ? floor : _floor;

        public Sprite GetWallItem(WallItemType type) => _wallItems.TryGetValue(type, out Sprite sprite) ? sprite : null;

        public Sprite GetFurniture(FurnitureType type) => _furniture.TryGetValue(type, out Sprite sprite) ? sprite : null;
    }

    [Serializable]
    public class HipRoof {
        [Tooltip("Лист на дом длинной стороной к нам и на дом торцом")]
        public Texture2D Front, EndOn;

        [Tooltip("Длинной стороной к нам, на две клетки глубже: для домов от четырёх этажей")]
        public Texture2D DeepFront;

        [Tooltip("Слуховое окно")]
        public Sprite Dormer;

        [Tooltip("Труба, если обычная из красного кирпича сливается с кровлей")]
        public Sprite Chimney;

        [Tooltip("Следы времени, ржавчина на железе или мох на шифере: чётные для левого ската, нечётные для ската к нам")]
        public List<Sprite> Rust;

        [Tooltip("Потёк под трубой и слуховым окном на скате к нам")]
        public Sprite ChimneyStreak, DormerStreak;
    }

    [Serializable]
    public class FenceSprites {
        [Tooltip("Соседние клетки забора слева направо")]
        public List<Sprite> Front;

        public Sprite Post;
    }
}
