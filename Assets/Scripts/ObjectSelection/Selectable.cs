using System;
using UnityEngine;

public abstract class Selectable : MonoBehaviour {
    [HideInInspector]
    public bool Selected;

    public Action OnSelect;

    public virtual void SetSelected(bool isSelected) {
        Selected = isSelected;
    }

    public abstract object GetData(Race race);
}