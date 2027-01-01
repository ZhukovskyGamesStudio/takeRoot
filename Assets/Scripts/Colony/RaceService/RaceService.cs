using UniRx;

public class RaceService : IRaceService {
    private readonly INetworkService _networkService;

    public RaceService(INetworkService networkService) {
        _networkService = networkService;
    }

    public ReactiveProperty<Race> RaceReactive => _networkService.MyRace;
}