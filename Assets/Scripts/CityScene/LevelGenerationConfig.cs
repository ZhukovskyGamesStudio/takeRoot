using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Из чего собираются сгенерированные дома и улица: только готовые префабы и тайлы
    [CreateAssetMenu(fileName = "LevelGenerationConfig", menuName = "Scriptable Objects/LevelGenerationConfig", order = 0)]
    public class LevelGenerationConfig : ScriptableObject {
        [field: SerializeField]
        public AYellowpaper.SerializedCollections.SerializedDictionary<FurnitureType, GridObject> Prefabs { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Разные рисунки одного предмета, у машин это цвета. FurniturePlan.View выбирает рисунок по кругу")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<FurnitureType, FurnitureViews> Views { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Рисунки травинок по видам. Саму землю под ними рисует GrassPainter")]
        public List<GrassSprites> GrassTiles { get; private set; }

        [field: SerializeField]
        public TileBase Floor { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Полы квартир, частных домов и подъездов. У остальных построек пол записан в стиле")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<FloorType, TileBase> Floors { get; private set; } = new();

        [field: SerializeField]
        public RoomColors Colors { get; private set; }

        [field: SerializeField]
        public WallpaperEdges WallpaperEdges { get; private set; }

        [field: SerializeField]
        public ThresholdTiles MetalThreshold { get; private set; }

        [field: SerializeField]
        public ThresholdTiles WoodenThreshold { get; private set; }

        [field: SerializeField]
        public TileBase InnerWall { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Стена, видимая с улицы: кирпич вместо обоев")]
        public TileBase StreetWall { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Стена над проёмом: внутри дома и со стороны улицы")]
        public TileBase InnerLintel { get; private set; }

        [field: SerializeField]
        public TileBase StreetLintel { get; private set; }

        [field: SerializeField]
        public WallDecor DoorFrame { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Окно, каким его видно из комнаты и с улицы")]
        public WallDecor InnerWindow { get; private set; }

        [field: SerializeField]
        public WallDecor StreetWindow { get; private set; }

        [field: SerializeField]
        public WallDecor OpenCurtains { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Закрывают окно целиком и не пропускают свет")]
        public WallDecor ClosedCurtains { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Всё, что висит на стенах")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<WallItemType, WallDecor> WallItems { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Лестница поднимается вправо. Наверху на её месте проём с перилами")]
        public GridObject Stairs { get; private set; }

        [field: SerializeField]
        public GridObject StairsOpening { get; private set; }

        [field: Header("Снаружи дома")]
        [field: SerializeField]
        public Roof Roof { get; private set; }

        [field: SerializeField]
        public Sprite Chimney { get; private set; }

        [field: SerializeField]
        public Sprite Antenna { get; private set; }

        [field: SerializeField]
        public Sprite Skylight { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Крыльцо у двери, обращённой к нам, и у двери с другой стороны дома")]
        public SpriteRenderer Porch { get; private set; }

        [field: SerializeField]
        public SpriteRenderer BackPorch { get; private set; }

        [field: SerializeField]
        public WallDecor PorchCanopy { get; private set; }

        [field: SerializeField]
        public WallDecor PorchLamp { get; private set; }

        [field: SerializeField]
        public HouseSocket Socket { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Без рисунка: он спрятан в стене, его видно и можно выбрать только в линзе воды")]
        public SwitchPanel WaterMeter { get; private set; }

        [field: SerializeField]
        public WallDecor HouseNumber { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Таблички с нечётными номерами по порядку")]
        public List<Sprite> HouseNumbers { get; private set; }

        [field: SerializeField]
        public GridObject Fence { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Доски забора и трава у стен: рисунок с опорой у земли")]
        public SpriteRenderer FencePart { get; private set; }

        [field: SerializeField]
        public List<Sprite> GrassTufts { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Разные клумбы, чтобы у соседей не повторялись")]
        public List<Sprite> FlowerBeds { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Полосы цветника под окнами домов с подъездами")]
        public List<Sprite> FlowerStrips { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Большое дерево: без побелки и с побелённым стволом")]
        public List<Sprite> BigTrees { get; private set; }

        [field: SerializeField]
        public List<Sprite> Bushes { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Берёзы разной высоты")]
        public List<Sprite> Birches { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Тень дома на земле: справа и под передней стеной")]
        public SpriteRenderer SideShadow { get; private set; }

        [field: SerializeField]
        public SpriteRenderer FrontShadow { get; private set; }

        [field: SerializeField]
        [field: Tooltip("На входном тамбуре у боковой стены пятиэтажки: угол слева от дома и тень дома справа")]
        public Sprite PorchCornerShadow { get; private set; }

        [field: SerializeField]
        public Sprite PorchCastShadow { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Дома на улице берут стили по очереди, поэтому соседние не похожи")]
        public List<HouseStyle> Styles { get; private set; }

        [field: Header("Многоэтажки")]
        [field: SerializeField]
        [field: Tooltip("Фасад, плоская крыша и подъезд домов в четыре-пять этажей. У квартир стили обычных домов")]
        public List<HouseStyle> ApartmentHouses { get; private set; }

        [field: SerializeField]
        [field: Tooltip("То же у девятиэтажек")]
        public List<HouseStyle> TallHouses { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Лестницы в два марша: подъезды, школы, сады и подвалы под ними")]
        public List<StairwellView> Stairwells { get; private set; }

        [field: SerializeField]
        public List<StairwellPaint> StairwellPaints { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Вход в боковой стене: улица слева от дома и справа")]
        public SideEntranceSprites WestEntrance { get; private set; }

        [field: SerializeField]
        public SideEntranceSprites EastEntrance { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Крыльцо и козырёк за дальней стеной. Опора рисунков — левый нижний угол")]
        public Sprite PorchBehind { get; private set; }

        [field: SerializeField]
        public Sprite CanopyBehind { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Коврик за порогом бокового входа")]
        public Sprite SideMat { get; private set; }

        [field: SerializeField]
        public SpriteRenderer ApartmentPorch { get; private set; }

        [field: SerializeField]
        public WallDecor BalconyDoor { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Застеклённый последний")]
        public List<Balcony> Balconies { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Машины одной модели разного цвета")]
        public List<Sprite> Sedans { get; private set; }

        [field: SerializeField]
        public List<Sprite> Hatchbacks { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Двух-трёхэтажные дома: фасад и шатровая крыша")]
        public List<HouseStyle> LowRiseHouses { get; private set; }

        [field: Header("У улиц")]
        [field: SerializeField]
        public List<Sprite> Kiosks { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Гаражи и трансформаторная будка")]
        public HouseStyle UtilityBuilding { get; private set; }

        [field: SerializeField]
        public List<Sprite> Gates { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Дощатые сараи во дворах, соседние ряды отделаны по-разному")]
        public List<HouseStyle> ShedBuildings { get; private set; }

        [field: SerializeField]
        public List<Sprite> ShedDoors { get; private set; }

        [field: SerializeField]
        public HouseStyle ShopBuilding { get; private set; }

        [field: SerializeField]
        public WallDecor ShopSign { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Соседние магазины берут вывески по очереди")]
        public List<Sprite> ShopSigns { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Цветной фриз вдоль всего магазина, в том же порядке, что и вывески")]
        public List<Sprite> ShopBands { get; private set; }

        [field: SerializeField]
        public HouseStyle SupermarketBuilding { get; private set; }

        [field: SerializeField]
        public Sprite SupermarketSign { get; private set; }

        [field: SerializeField]
        public Sprite SupermarketPorch { get; private set; }

        [field: SerializeField]
        public Sprite SupermarketCanopy { get; private set; }

        [field: SerializeField]
        public WallDecor Showcase { get; private set; }

        [field: SerializeField]
        public List<Sprite> SupermarketWindows { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Лифтовая будка на крыше девятиэтажки")]
        public Sprite MachineRoom { get; private set; }

        [field: SerializeField]
        public List<Sprite> ShopShelves { get; private set; }

        [field: SerializeField]
        public List<Sprite> ShopFridges { get; private set; }

        [field: Header("Школа и детский сад")]
        [field: SerializeField]
        public HouseStyle SchoolBuilding { get; private set; }

        [field: SerializeField]
        public HouseStyle KindergartenBuilding { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Подвал дома с подъездами, школы и детского сада")]
        public HouseStyle Basement { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Погреб частного дома")]
        public HouseStyle Cellar { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Приставная лестница в погребе и люк над ней")]
        public GridObject CellarLadder { get; private set; }

        [field: SerializeField]
        public GridObject CellarHatch { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Земля вокруг подвалов")]
        public Sprite Soil { get; private set; }

        [field: SerializeField]
        public WallDecor SchoolSign { get; private set; }

        [field: SerializeField]
        public WallDecor KindergartenSign { get; private set; }

        [field: SerializeField]
        [field: Tooltip("У соседних групп шкафчики разного цвета")]
        public List<Sprite> KidsLockers { get; private set; }

        [field: SerializeField]
        public Material TileMaterial { get; private set; }

        [field: Header("Плоские крыши")]
        [field: SerializeField]
        public List<Sprite> RoofPatches { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Пятна сырости и выгоревшего рубероида. Нулевое — высохшая лужа, она лежит под воронкой")]
        public List<Sprite> RoofStains { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Вентшахта под бетонной плитой, труба стояка, люк на крышу и наружный блок магазина")]
        public Sprite RoofVent { get; private set; }

        [field: SerializeField]
        public Sprite RoofPipe { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Воронка внутреннего водостока")]
        public Sprite RoofDrain { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Листы рубероида для гаражей, сараев, будок и тамбуров. Раскладка — в felt.py")]
        public List<Texture2D> FeltRoofs { get; private set; }

        [field: SerializeField]
        public Sprite RoofHatch { get; private set; }

        [field: SerializeField]
        public Sprite RoofUnit { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Толстая кирпичная труба на шатровых крышах")]
        public Sprite WideChimney { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Что видно с улицы за стеклом на верхних этажах: тюль, шторы, жалюзи. Рисунок ровно по стёклам окна")]
        public List<Sprite> BehindWindows { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Уличное окно с деревянной рамой, той же величины, что обычное")]
        public Sprite OldWindow { get; private set; }

        [field: SerializeField]
        public List<Sprite> WindowDrips { get; private set; }

        [field: SerializeField]
        public List<Sprite> RoofDrips { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Восемь клеток трубы вдоль фасада и стояк от земли")]
        public Sprite GasPipe { get; private set; }

        [field: SerializeField]
        public Sprite GasRiser { get; private set; }

        [field: Header("Городские сети")]
        [field: SerializeField]
        [field: Tooltip("Люки по сетям, которым принадлежат колодцы")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<NetworkKind, HatchSprites> Hatches { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Ливневая решётка у бордюра: улица поперёк экрана и вдоль")]
        public Sprite DrainGrate { get; private set; }

        [field: SerializeField]
        public Sprite DrainGrateSide { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Что выбирается на месте колодца и тепловой камеры, если в них есть задвижка")]
        public SwitchPanel Manhole { get; private set; }

        [field: SerializeField]
        public SwitchPanel HeatChamber { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Все трубы подвала и стояки квартир одним листом, места кусков в PipeSheet")]
        public Texture2D Pipes { get; private set; }
    }
}
