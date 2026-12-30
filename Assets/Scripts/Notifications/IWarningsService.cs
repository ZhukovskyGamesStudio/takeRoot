using System;
using System.Collections.Generic;

public interface IWarningsService : IService {
    // Предупреждение другой системы. Раз в секунду спрашивает о своих поселенцах, null — причины больше нет
    void Add(NotificationType type, Func<List<AI.Settler>, WarningData> get);
}
