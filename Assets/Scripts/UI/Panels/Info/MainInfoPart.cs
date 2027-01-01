using TMPro;
using UnityEngine;

public class MainInfoPart : MonoBehaviour {
    [SerializeField]
    private ImageTextPair _mainIconText;

    [SerializeField]
    private TextMeshProUGUI _descriptionText, _hpText;

    private MainInfoData _infoData;
    private float? _nameHeight;

    public void SetData(MainInfoData infoData) {
        _infoData = infoData;
        _mainIconText.SetData(infoData.Icon, infoData.Name);
        _descriptionText.SetLocalized(infoData.Description);

        // Без описания имя стоит по середине, вровень со значком
        RectTransform name = _mainIconText.Text;
        _nameHeight ??= name.anchoredPosition.y;
        name.anchoredPosition = new Vector2(name.anchoredPosition.x, string.IsNullOrEmpty(infoData.Description) ? 0f : _nameHeight.Value);

        // Прочность пока никто не считает: щит с нарисованным числом не показываем
        if (_hpText != null) {
            _hpText.transform.parent.gameObject.SetActive(false);
        }
    }
}