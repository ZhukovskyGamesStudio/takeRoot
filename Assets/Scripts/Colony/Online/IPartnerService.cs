using System;
using System.Threading;
using Cysharp.Threading.Tasks;

// Второй игрок: есть ли он и построил ли уже свой город
public interface IPartnerService : IService {
    bool HasPartner { get; }

    // Второй возвращается в идущую партию и ещё строит город. До конца постройки хост играет один, но время стоит
    bool IsArriving { get; }

    // Вдвоём в этой партии уже играли, и место второго игрока закреплено за его расой
    bool HadPartner { get; }

    // Второй пропал посреди игры. У хоста она с этой минуты идёт как одиночная, второй игрок оказывается в меню и может вернуться
    event Action Left;

    // Только у хоста: второй входит, пропал, не достроив, снова играет
    event Action Arriving;
    event Action ArrivalFailed;
    event Action Returned;

    // Уходит сам игрок
    void Leave();

    // Хост не хочет ждать, пока второй достроит
    void Refuse();

    // Отметка своего города: по ней видно, что у обоих города одинаковые
    void SetCityMark(int mark);

    // Хост ждёт, пока второй игрок достроит
    UniTask WaitUntilReady();

    // Второй игрок сообщает, что достроил, и ждёт, пока хост его услышит
    UniTask ReportReady(CancellationToken cancellation);
}
