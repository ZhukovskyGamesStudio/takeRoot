using UnityEngine;

// Дверь ребром или её косяк опускается вместе с боковой стеной: во весь рост она перегораживала бы открытый проём
public class EdgeDoorView : MonoBehaviour {
    private SpriteRenderer _view;
    private Sprite _full, _low;
    private Vector2Int _wall;

    // wall — стена ближе к нам, чем проём
    public void Init(SpriteRenderer view, Sprite low, Vector2Int wall) {
        _view = view;
        _full = view.sprite;
        _low = low;
        _wall = wall;
    }

    private void OnEnable() {
        ActiveObjects<EdgeDoorView>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<EdgeDoorView>.Remove(this);
    }

    public void UpdateHeight(WallsView walls) {
        _view.sprite = walls.IsCut(_wall) ? _low : _full;
    }
}
