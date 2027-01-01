using System;
using System.Linq;
using Survival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Группа видов: щелчок по названию разрешает или запрещает её целиком
public class StorageGroupView : MonoBehaviour {
    [SerializeField]
    private Button _button;

    [SerializeField]
    private Image _mark;

    [SerializeField]
    private Sprite _allowedIcon, _forbiddenIcon;

    [SerializeField]
    private Color _markColor, _partialColor;

    [SerializeField]
    private TextMeshProUGUI _name;

    [SerializeField]
    private StorageCellView _cellSample;

    private LineList<StorageCellView> _cells;
    private Action _onClick;

    private void Awake() {
        _button.onClick.AddListener(() => _onClick());
    }

    public void SetData(ResourceGroup group, ResourceSet allowed, ResourcesTable table, Action<ResourceSet, bool> onChange) {
        _cells ??= new LineList<StorageCellView>(_cellSample);
        int count = group.Types.Count(allowed.Contains);
        bool isWhole = count == group.Types.Count;
        _onClick = () => onChange(ResourceSet.Of(group.Types), !isWhole);
        _name.SetLocalized(group.NameKey);
        _mark.sprite = count > 0 ? _allowedIcon : _forbiddenIcon;
        _mark.color = count > 0 && !isWhole ? _partialColor : _markColor;
        _cells.Show(group.Types, (cell, type) => {
            bool isAllowed = allowed.Contains(type);
            cell.SetData(table.ResourceIconsDictionary[type], type.GetNameKey(), isAllowed, () => onChange(ResourceSet.Of(new[] { type }), !isAllowed));
        });
    }
}
