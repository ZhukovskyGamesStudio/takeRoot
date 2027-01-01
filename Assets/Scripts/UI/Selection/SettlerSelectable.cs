using UnityEngine;

public class SettlerSelectable : Selectable {
    [SerializeField]
    private AI.Settler _settler;

    [SerializeField]
    private MainInfoData _mainInfoData;

    [SerializeField]
    private SpriteRenderer _selectionMark, _shadow;

    public AI.Settler Settler => _settler;

    // Гостем ещё никто не командует
    public override bool IsVisible => !_settler.IsGuest;

    public override void SetSelected(bool isSelected) {
        base.SetSelected(isSelected);
        // У каждого вида поселенцев тень стоит по-своему, метка ложится точно под неё
        _selectionMark.transform.position = _shadow.bounds.center;
        _selectionMark.gameObject.SetActive(isSelected);
        _settler.Mover.SwitchPathLine(isSelected);
    }

    public override object GetData(Race race) {
        if (race == _settler.Data.names.Race) {
            return _settler.Data;
        }
        var res = new InfoDataCombined {
            MainInfoData = _mainInfoData
        };
        res.MainInfoData.Name = _settler.Data.names.Name;

        return res;
    }
}