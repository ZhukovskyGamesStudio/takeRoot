using System;
using System.Collections.Generic;

// Общее состояние двух игроков. Хост считает игру и рассылает изменившееся, второй игрок читает и просит хоста сделать за него.
// Система описывает только, что записать и как прочитать. Сравнивать с прошлым разом и слать умеет сервис
public interface ISharingService : IService {
    // Состояние целиком: хост пишет, второй игрок читает. Уходит, только когда записанное изменилось
    void Share(string key, Action<SharedWriter> write, Action<SharedReader> read, float interval = 0.5f);

    // То же для многих однотипных вещей: уходят только те, что изменились. Если вещи у второго игрока ещё нет, readId возвращает null
    void ShareEach<T>(string key, Func<IEnumerable<T>> items, Action<SharedWriter, T> writeId, Action<SharedWriter, T> write, Func<SharedReader, T> readId,
        Action<SharedReader, T> read, float interval = 0.5f) where T : class;

    // То, о чём в игре говорят только разовые сообщения. Уходит один раз, когда второй игрок вернулся в идущую партию и построил город заново.
    // read ставит всё как есть: без звуков, новостей и анимаций, и повторное чтение ничего не портит
    void CatchUp(string key, Action<SharedWriter> write, Action<SharedReader> read);
    void CatchUpEach<T>(string key, Func<IEnumerable<T>> items, Action<SharedWriter, T> writeId, Action<SharedWriter, T> write, Func<SharedReader, T> readId,
        Action<SharedReader, T> read) where T : class;

    // Случившееся один раз: звук, вспышка, сообщение. Хост зовёт Tell, handle сработает только у второго игрока
    void Listen(string key, Action<SharedReader> handle);
    void Tell(string key, Action<SharedWriter> write = null);

    // Просьба игрока, которую выполняет хост. У самого хоста и в соло выполняется сразу. Race — кто просит
    void Answer(string key, Action<Race, SharedReader> handle);
    void Ask(string key, Action<SharedWriter> write = null);
}
