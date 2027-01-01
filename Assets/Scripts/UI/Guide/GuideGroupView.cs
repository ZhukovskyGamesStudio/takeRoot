using System;
using TMPro;
using UnityEngine;

namespace Survival {
    public class GuideGroupView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _title;

        [SerializeField]
        private GuideItemView _itemSample;

        private LineList<GuideItemView> _items;

        public void SetData(GuideGroup group, Action<string> onClick) {
            _items ??= new LineList<GuideItemView>(_itemSample);
            _title.text = group.Title;
            _items.Show(group.Items, (view, item) => view.SetData(item, onClick));
        }
    }
}
