using System.Collections.Generic;
using UnityEngine;

// Настройки по типу файла. Какие типы есть и откуда они грузятся, перечислено в ConfigsProvider
public interface IConfigsProvider : IService {
    T Get<T>() where T : ScriptableObject;
    List<T> GetAll<T>() where T : ScriptableObject;
}
