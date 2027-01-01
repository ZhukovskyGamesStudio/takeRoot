using Cysharp.Threading.Tasks;

public interface ILevelGenerationService : IService {
    public UniTask Generate();

    // Второй игрок: город построен, ждём хоста
    public UniTask Join();
}