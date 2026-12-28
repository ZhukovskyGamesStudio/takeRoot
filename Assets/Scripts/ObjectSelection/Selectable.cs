using System;
using UnityEngine;

public abstract class Selectable : MonoBehaviour {
    [HideInInspector]
    public bool Selected;

    public Action OnSelect;

    // Под туманом и крышей не выбирается
    public virtual bool IsVisible => !TryGetComponent(out CommandTarget target) || target.IsExplored;

    public virtual void SetSelected(bool isSelected) {
        Selected = isSelected;
    }

    public abstract object GetData(Race race);
}