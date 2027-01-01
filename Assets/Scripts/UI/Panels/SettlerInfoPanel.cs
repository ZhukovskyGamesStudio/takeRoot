using CodeBase.Services;
using System;
using TMPro;
using UnityEngine;
using AI;
using UnityEngine.UI;

public class SettlerInfoPanel : MonoBehaviour {
    [SerializeField]
    private TextMeshProUGUI _nameText, _typeText, _conditionText;

    [SerializeField]
    private GameObject _nameContainer, _editNameContainer;

    [SerializeField]
    private TMP_InputField _nameInput;

    [SerializeField]
    private TextMeshProUGUI _satietyBarName;

    [SerializeField]
    private Image _hpFill, _stressFill, _conditionIcon;

    [SerializeField]
    private Slider _hpSlider, _stressSlider, _hungerSlider, _energySlider, _conditionSlider;

    [SerializeField]
    private Gradient _hpGradient, _stressGradient;

    [SerializeField]
    private Transform _settlerCamera;

    [SerializeField]
    private SerializedDictionary<SettlerCondition, Sprite> _conditionSprites;

    [SerializeField]
    private int _settlerRenderLayer, _settlerDefaultLayer;
    
    private AI.SettlerData _settlerData;
    private Action _onClose;
    private GameObject _settlerObject;

    public void SetData(AI.SettlerData settlerData, GameObject settlerObject, Action onClose) {
        if (_settlerObject != null) {
            SetSettlerLayer(_settlerObject, _settlerDefaultLayer);
        }
        
        _settlerData = settlerData;
        _settlerObject = settlerObject;

        SetSettlerLayer(_settlerObject, _settlerRenderLayer);

        _onClose = onClose;

        _nameContainer.SetActive(true);
        _editNameContainer.SetActive(false);

        _satietyBarName.SetLocalized(settlerData.names.Race == Race.Plants ? "Вода" : "Зарядка");

        UpdateData();
    }

    // Поселенец сдвигается в корутине уже после Update: иначе камера отстаёт на кадр, и он съезжает из центра
    private void LateUpdate() {
        if (_settlerObject != null) {
            _settlerCamera.position = _settlerObject.transform.position + new Vector3(0, 0.5f, -10);
        }
    }

    private void SetSettlerLayer(GameObject settler, int layer) {
        settler.layer = layer;
        foreach (Transform child in settler.transform) {
            SetSettlerLayer(child.gameObject, layer);
        }
    }

    public void Close() {
        _onClose.Invoke();
    }

    public void UpdateData() {
        _nameText.SetLocalized(_settlerData.names.Name);

        float hp = _settlerData.needs.Value.Hp / _settlerData.needs.Value.MaxHp;
        float stress = 1 - _settlerData.needs.Value.StressData.Percentage;
        float satiety = _settlerData.needs.Value.SatietyData.Percentage;
        float energy = _settlerData.needs.Value.Energy.Percentage;
        float care = _settlerData.needs.Value.CareData.Percentage;

        _hpSlider.value = hp;
        _stressSlider.value = stress;
        _hungerSlider.value = satiety;
        _energySlider.value = energy;
        _conditionSlider.value = care;

        _hpFill.color = _hpGradient.Evaluate(hp);
        _stressFill.color = _stressGradient.Evaluate(stress);

        _typeText.SetLocalized(_settlerData.names.Subrace.GetNameKey());
        // «Нейтральное» ничего не говорит, а настроение видно и здесь
        bool isNeutral = _settlerData.Condition == SettlerCondition.Neutral;
        _conditionText.SetLocalized(isNeutral ? Survival.MoodText.GetKey(ServiceLocator.Container.Single<IConfigsProvider>().Get<Survival.MoodConfig>(), stress * 100f) : _settlerData.Condition.GetNameKey());

        _conditionIcon.sprite = _conditionSprites[_settlerData.Condition];
    }

    public void StartEdit() {
        _nameContainer.SetActive(false);
        _editNameContainer.SetActive(true);

        _nameInput.text = _nameText.text;
    }

    public void EndEdit(bool apply) {
        _nameContainer.SetActive(true);
        _editNameContainer.SetActive(false);

        if (_nameInput.text == string.Empty || !apply) {
            return;
        }

        _nameText.SetLocalized(_nameInput.text);
        _settlerObject.GetComponent<Settler>().RenameServerRpc(_nameInput.text);
    }
}