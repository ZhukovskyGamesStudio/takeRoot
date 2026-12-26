using UnityEngine;

// Второй этаж лежит на той же карте, но выше всей улицы: так у него свои клетки, свет, туман и мебель,
// а остальной игре не нужно знать, что этажей два. На экране он нарисован ровно над первым
public static class Storeys {
    public const int MapOffset = 130;

    // Пол второго этажа выше первого на целую стену
    public const int Height = WallsView.FULL_WALL_HEIGHT;

    private const int UpperStart = 112;

    // Насколько место на карте второго этажа дальше своего места на экране над первым
    public static readonly Vector2 ViewShift = new(0f, MapOffset - Height);

    public static bool IsUpper(float y) => y >= UpperStart;

    public static int GetGroundY(int y) => IsUpper(y) ? y - MapOffset : y;

    public static bool IsStairsStep(Vector2 from, Vector2 to) => IsUpper(from.y) != IsUpper(to.y);

    // Пока идут по лестнице, находятся на карте первого этажа и поднимаются вдоль рисунка ступеней
    public static Vector2 GetPositionOnStairs(Vector2 from, Vector2 to, float progress) {
        bool isGoingUp = IsUpper(to.y);
        Vector2 foot = isGoingUp ? from : to, top = (isGoingUp ? to : from) - ViewShift;
        return Vector2.Lerp(foot, top, isGoingUp ? progress : 1f - progress);
    }
}
