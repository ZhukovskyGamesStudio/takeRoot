using TMPro;
using UnityEngine;

public class MainInfoPart : MonoBehaviour {
    [SerializeField]
    private ImageTextPair _mainIconText;

    [SerializeField]
    private TextMeshProUGUI _descriptionText, _hpText;

    private float? _nameHeight;

    public void SetData(MainInfoData infoData, bool hasDescription) {
        string description = hasDescription ? infoData.Description : string.Empty;
        _mainIconText.SetData(infoData.Icon, infoData.Name);
        _descriptionText.SetLocalized(description);

        // Без описания имя стоит по середине, вровень со значком
        RectTransform name = _mainIconText.Text;
        _nameHeight ??= name.anchoredPosition.y;
        name.anchoredPosition = new Vector2(name.anchoredPosition.x, string.IsNullOrEmpty(description) ? 0f : _nameHeight.Value);

        // Прочность пока никто не считает: щит с нарисованным числом не показываем
        if (_hpText != null) {
            _hpText.transform.parent.gameObject.SetActive(false);
        }
    }
}