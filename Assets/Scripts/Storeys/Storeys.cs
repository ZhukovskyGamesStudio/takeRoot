using UnityEngine;

// Верхние этажи лежат на той же карте, но выше всей земли, один над другим: так у каждого свои клетки, свет, туман
// и мебель, а остальной игре не нужно о них знать. На экране этаж нарисован ровно над предыдущим.
// Подвалы, этаж −1, лежат так же, полосой ниже земли
public static class Storeys {
    // Пол этажа выше предыдущего на целую стену
    public const int Height = WallsView.FULL_WALL_HEIGHT;

    // Над последним рядом земли ещё видны крыши
    private const int GapAboveGround = 26, UpperGap = 18;

    // Приставная лестница занимает две клетки между нижней и верхней, марш намного длиннее
    private const float LadderReach = 3.5f;

    // Во сколько клеток пути обходится этаж вместе с дорогой до лестницы
    private const float StairsLength = 15f;

    public const int Basement = -1;

    private static int _upperStart = 112;

    // Есть ли подвал хоть под одним домом. Без них ниже земли на карте ничего нет
    public static bool HasBasements { get; private set; }

    // Сколько этажей в самом высоком доме, без подвала
    public static int Count { get; private set; } = 1;
    public static int MapOffset { get; private set; } = 130;

    // Насколько место на карте этажа дальше своего места на экране над первым
    public static Vector2 GetViewShift(int storey) => new(0f, storey * (MapOffset - Height));

    public static void Place(RectInt ground, int count, bool hasBasements) {
        Count = count;
        HasBasements = hasBasements;
        MapOffset = ground.height + GapAboveGround;
        _upperStart = ground.yMax + UpperGap;
    }

    // Счёт с нуля, подвал −1
    public static int GetStorey(float y) => Mathf.Max(1 + Mathf.FloorToInt((y - _upperStart) / MapOffset), HasBasements ? Basement : 0);

    public static bool IsUpper(float y) => y >= _upperStart;

    public static bool IsUnderground(float y) => GetStorey(y) < 0;

    // Листают по кругу: вверх до последнего, потом подвал и снова первый
    public static int GetNext(int storey) => storey < Count - 1 ? storey + 1 : HasBasements ? Basement : 0;

    public static int GetGroundY(int y) => y - GetStorey(y) * MapOffset;

    // Сколько примерно идти. По карте до подвала под ногами сотни клеток, и всё лежащее там всегда выходило самым дальним
    public static float GetWalkDistance(Vector2 from, Vector2 to) {
        int storeys = GetStorey(to.y) - GetStorey(from.y);
        return Vector2.Distance(from, new Vector2(to.x, to.y - storeys * MapOffset)) + Mathf.Abs(storeys) * StairsLength;
    }

    public static bool IsStairsStep(Vector2 from, Vector2 to) => GetStorey(from.y) != GetStorey(to.y);

    // Пока идут по лестнице, находятся на карте нижнего из двух этажей и поднимаются вдоль рисунка ступеней
    public static Vector2 GetPositionOnStairs(Vector2 from, Vector2 to, float progress) {
        bool isGoingUp = to.y > from.y;
        Vector2 foot = isGoingUp ? from : to, top = (isGoingUp ? to : from) - GetViewShift(1);
        float height = isGoingUp ? progress : 1f - progress;
        return Mathf.Abs(top.x - foot.x) <= LadderReach ? GetPositionOnLadder(foot, top, height) : Vector2.Lerp(foot, top, height);
    }

    // Подойти к приставной лестнице и подняться до люка прямо вверх. Из люка вылезают уже на своём этаже
    private static Vector2 GetPositionOnLadder(Vector2 foot, Vector2 top, float progress) {
        float ladder = (foot.x + top.x) / 2f, approach = Mathf.Abs(ladder - foot.x), way = progress * (approach + top.y - foot.y);
        return way < approach ? new Vector2(Mathf.Lerp(foot.x, ladder, way / approach), foot.y) : new Vector2(ladder, foot.y + way - approach);
    }
}
