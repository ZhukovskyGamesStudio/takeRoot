using UnityEngine;

// Верхние этажи лежат на той же карте, но выше всей земли, один над другим: так у каждого свои клетки, свет, туман
// и мебель, а остальной игре не нужно о них знать. На экране этаж нарисован ровно над предыдущим
public static class Storeys {
    // Пол этажа выше предыдущего на целую стену
    public const int Height = WallsView.FULL_WALL_HEIGHT;

    // Над последним рядом земли ещё видны крыши
    private const int GapAboveGround = 26, UpperGap = 18;

    private static int _upperStart = 112;

    // Сколько этажей в самом высоком доме
    public static int Count { get; private set; } = 1;
    public static int MapOffset { get; private set; } = 130;

    // Насколько место на карте этажа дальше своего места на экране над первым
    public static Vector2 GetViewShift(int storey) => new(0f, storey * (MapOffset - Height));

    public static void PlaceAbove(RectInt ground, int count) {
        Count = count;
        MapOffset = ground.height + GapAboveGround;
        _upperStart = ground.yMax + UpperGap;
    }

    // Счёт с нуля
    public static int GetStorey(float y) => y < _upperStart ? 0 : 1 + Mathf.FloorToInt((y - _upperStart) / MapOffset);

    public static bool IsUpper(float y) => y >= _upperStart;

    public static int GetGroundY(int y) => y - GetStorey(y) * MapOffset;

    public static bool IsStairsStep(Vector2 from, Vector2 to) => GetStorey(from.y) != GetStorey(to.y);

    // Пока идут по лестнице, находятся на карте нижнего из двух этажей и поднимаются вдоль рисунка ступеней
    public static Vector2 GetPositionOnStairs(Vector2 from, Vector2 to, float progress) {
        bool isGoingUp = to.y > from.y;
        Vector2 foot = isGoingUp ? from : to, top = (isGoingUp ? to : from) - GetViewShift(1);
        return Vector2.Lerp(foot, top, isGoingUp ? progress : 1f - progress);
    }
}
