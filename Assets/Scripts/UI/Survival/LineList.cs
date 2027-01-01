using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    // Строки списка под одним родителем: лишние прячутся, а не удаляются, чтобы ежесекундное обновление не мусорило
    public class LineList<T> where T : Component {
        private readonly T _sample;
        private readonly Transform _parent;
        private readonly List<T> _lines = new();

        public T this[int index] => _lines[index];

        // Образец лежит в самом префабе панели
        public LineList(T sample) {
            _sample = sample;
            _parent = sample.transform.parent;
            sample.gameObject.SetActive(false);
        }

        public void Show<TData>(IReadOnlyList<TData> data, Action<T, TData> set) {
            while (_lines.Count < data.Count) {
                // Сразу за прежними: под списком в той же панели могут стоять другие
                T line = Object.Instantiate(_sample, _parent);
                line.transform.SetSiblingIndex(_sample.transform.GetSiblingIndex() + _lines.Count + 1);
                _lines.Add(line);
            }

            for (int i = 0; i < _lines.Count; i++) {
                bool isUsed = i < data.Count;
                if (_lines[i].gameObject.activeSelf != isUsed) {
                    _lines[i].gameObject.SetActive(isUsed);
                }

                if (isUsed) {
                    set(_lines[i], data[i]);
                }
            }
        }
    }
}
