namespace Survival {
    // Откуда поселенцы берут воду для кулеров и грядок: из крана, пока он течёт, с неба или из своего бака
    public interface IWaterSupplyService : IService {
        bool HasWater { get; }

        // Набрать воды. Из бака она при этом уходит. false — взять негде
        bool TryTake(float amount);
    }
}
