using CodeBase.Services;
using LevelGeneration;

// Идущая партия между сценами: пускает ли хост обратно второго игрока и возвращается ли в неё этот игрок
public static class RunningGame {
    // Хост уже расставил город и поселенцев. Раньше входить некуда
    public static bool IsOpen { get; private set; }

    // Второй игрок вошёл в партию, которая уже шла
    public static ReturnTicket Return { get; private set; }

    public static bool IsReturning => Return != null;

    // Нарисованный город собран прямо в сцене, и без сида его не повторить
    public static void Open() => IsOpen = LevelSelection.Type == LevelType.CityBlocks;

    public static void Close(ReturnTicket entering = null) {
        IsOpen = false;
        Return = entering;
    }

    // Второй возвращается за свою расу. Если хост начинал один, ему достаётся та, за которую хост сейчас не смотрит
    public static ReturnTicket CreateTicket() {
        MainGameNetworkData races = NetworkDataHolder.Instance.MainGameNetworkData;
        bool hadPartner = ServiceLocator.Container.Single<IPartnerService>().HadPartner;
        Race free = hadPartner ? races.ClientRace.Value : ServiceLocator.Container.Single<INetworkService>().MyRace.Value.GetOther();
        return new ReturnTicket(LevelSelection.CitySeed, LevelSelection.Blocks, free);
    }
}
