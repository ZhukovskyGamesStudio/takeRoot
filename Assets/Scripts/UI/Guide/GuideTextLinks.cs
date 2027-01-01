using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Survival {
    // Клик по ссылке внутри текста
    [RequireComponent(typeof(TMP_Text))]
    public class GuideTextLinks : MonoBehaviour, IPointerClickHandler {
        public event Action<string> OnClick;

        public void OnPointerClick(PointerEventData eventData) {
            TMP_Text text = GetComponent<TMP_Text>();
            int index = TMP_TextUtilities.FindIntersectingLink(text, eventData.position, eventData.pressEventCamera);
            if (index >= 0) {
                OnClick?.Invoke(text.textInfo.linkInfo[index].GetLinkID());
            }
        }
    }
}
