using Cysharp.Threading.Tasks;

// Второй игрок: есть ли он и построил ли уже свой город
public interface IPartnerService : IService {
    bool HasPartner { get; }

    // Хост ждёт, пока второй игрок достроит. mark — отметка города, по ней видно, что города одинаковые
    UniTask WaitUntilReady(int mark);

    // Второй игрок сообщает, что достроил, и ждёт, пока хост его услышит
    UniTask ReportReady(int mark);
}
