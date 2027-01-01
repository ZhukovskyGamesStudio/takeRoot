using UnityEngine;

// Клетка, на которой встанет поселенец: зелёная для растений, синяя для роботов, пополам для обоих
public class WorkplaceCellView : MonoBehaviour {
    [SerializeField]
    private SpriteRenderer _leftHalf, _rightHalf;

    [SerializeField]
    private GameObject _divider;

    [SerializeField]
    private Color _plantsColor = Color.green, _robotsColor = Color.blue;

    public void SetRaces(RaceFlags races) {
        _leftHalf.color = races.HasFlag(RaceFlags.Plants) ? _plantsColor : _robotsColor;
        _rightHalf.color = races.HasFlag(RaceFlags.Robots) ? _robotsColor : _plantsColor;
        _divider.SetActive(races == RaceFlags.Both);
    }
}