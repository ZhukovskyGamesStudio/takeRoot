using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct WorkRowData {
        public string Name, Mood;
        public Color MoodColor;
        public int[] Priorities;
    }

    public class WorkRowView : MonoBehaviour {
        [SerializeField]
        private Button _nameButton;

        [SerializeField]
        private TextMeshProUGUI _name, _mood;

        [SerializeField]
        private WorkCellView _cellSample;

        private LineList<WorkCellView> _cells;
        private int _index;

        public void SetData(WorkRowData data, int index, Action<int, int, int> onCellClick, Action<int> onNameClick) {
            _index = index;
            if (_cells == null) {
                _cells = new LineList<WorkCellView>(_cellSample);
                _nameButton.onClick.AddListener(() => onNameClick(_index));
            }

            _name.text = data.Name;
            _mood.SetText(data.Mood, data.MoodColor);
            int column = 0;
            _cells.Show(data.Priorities, (cell, priority) => {
                int work = column++;
                cell.SetData(priority, step => onCellClick(_index, work, step));
            });
        }
    }
}
