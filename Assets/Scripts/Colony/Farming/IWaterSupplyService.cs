using UnityEngine;

namespace Survival {
    // Откуда поселенцы берут воду для кулеров и грядок: из крана, пока он течёт, или из своего бака. Дождь и снег — только под открытым небом
    public interface IWaterSupplyService : IService {
        // Течёт ли вода прямо в этом месте
        bool HasWater(Vector2Int cell);

        // Налить на месте. Из бака вода при этом уходит. false — взять негде
        bool TryTake(Vector2Int cell, float amount);

        // На улице дождь или снег
        bool HasOpenWater { get; }

        // Ближайшее место под открытым небом, куда поселенец дойдёт за дождём или снегом
        bool TryFindOpenWater(AI.Settler settler, out Vector2Int cell);
    }
}
