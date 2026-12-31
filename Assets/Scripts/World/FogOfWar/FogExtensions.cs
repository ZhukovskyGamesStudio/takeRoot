using System.Linq;
using UnityEngine;

public static class FogExtensions {
    // Закрыт ли этаж с этим местом на карте целой крышей
    public static bool IsCovered(this IFogOfWarService fog, RectInt area) {
        return fog.OpaqueRoofs.Any(r => r.xMin <= area.center.x && r.xMax >= area.center.x && r.yMin <= area.yMax && r.yMax >= area.yMax);
    }
}
