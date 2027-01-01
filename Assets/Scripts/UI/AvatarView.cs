using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AvatarView : MonoBehaviour, IPointerDownHandler {
    private const float DOUBLE_CLICK_TIME = 0.3f;

    [SerializeField]
    private Image _bgImage, _gradientImage, _iconImage;

    [SerializeField]
    private Sprite _chamomile, _succulent, _toster, _lamp;

    [SerializeField]
    private Gradient _stressGradient, _hpGradient;

    [SerializeField]
    private Toggle _toggle;

    [SerializeField]
    private GameObject _directControlFrame, _directControlBadge;

    private AI.Settler _settler;
    private Action<SettlerSelectable> _onSelectSettler;
    private Action<AI.Settler> _onFocusSettler;
    private float _lastClickTime = float.NegativeInfinity;

    public void Init(AI.Settler settlerData, Action<SettlerSelectable> onSelectSettler, Action<AI.Settler> onFocusSettler, ToggleGroup toggleGroup) {
        _settler = settlerData;
        _onSelectSettler = onSelectSettler;
        _onFocusSettler = onFocusSettler;
        _toggle.group = toggleGroup;
        UpdateData();
    }

    public void UpdateData() {
        if (_settler == null || _settler.Data.Dead) {
            Destroy(gameObject);
            return;
        }

        _iconImage.sprite = _settler.Data.names.Subrace switch {
            Subrace.Chamomile => _chamomile,
            Subrace.Succulent => _succulent,
            Subrace.Toster => _toster,
            Subrace.Lamp => _lamp,
            _ => _iconImage.sprite
        };

        _directControlFrame.SetActive(_settler.Data.tactical.IsTactical);
        _directControlBadge.SetActive(_settler.Data.tactical.IsTactical);

        Settler_Needs needs = _settler.Data.needs.Value;
        float stressPercent = (float)needs.StressData.currentStress / needs.StressData.maxStress;
        float hpPercent = (float)needs.Hp / needs.MaxHp;

        _bgImage.color = _stressGradient.Evaluate(stressPercent);
        _gradientImage.color = _hpGradient.Evaluate(hpPercent);
    }

    public void OnPointerDown(PointerEventData eventData) {
        if (eventData.button != PointerEventData.InputButton.Left) {
            return;
        }

        bool isDoubleClick = Time.unscaledTime - _lastClickTime < DOUBLE_CLICK_TIME;
        _lastClickTime = isDoubleClick ? float.NegativeInfinity : Time.unscaledTime;
        if (!isDoubleClick) {
            return;
        }

        // Второй клик снял бы выделение: сбрасываем тоггл заранее, чтобы клик снова его включил
        _toggle.SetIsOnWithoutNotify(false);
        _onFocusSettler?.Invoke(_settler);
    }

    public void Select(bool isOn) {
        if (!isOn) {
            return;
        }

        _onSelectSettler?.Invoke(_settler.GetComponent<SettlerSelectable>());
    }
}