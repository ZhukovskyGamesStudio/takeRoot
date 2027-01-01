using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Survival {
    // Прозрачный лист поверх всего, пока зажат Alt: клик достаётся справочнику, а не кнопке под ним
    public class GuidePickArea : MonoBehaviour, IPointerClickHandler {
        public event Action<Vector2> OnClick;

        public void OnPointerClick(PointerEventData eventData) => OnClick?.Invoke(eventData.position);
    }
}
