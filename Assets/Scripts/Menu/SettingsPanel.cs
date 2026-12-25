using UnityEngine;
using UnityEngine.UI;

public class SettingsPanel : MonoBehaviour {
    [SerializeField]
    private MainMenuPanel _mainMenuPanel;

    [SerializeField]
    private Button _russianButton, _englishButton;

    private void Awake() {
        _russianButton.onClick.AddListener(() => SelectLanguage(Language.Russian));
        _englishButton.onClick.AddListener(() => SelectLanguage(Language.English));
    }

    public void Show() {
        gameObject.SetActive(true);
        _mainMenuPanel.Close();
        UpdateButtons();
    }

    public void Back() {
        gameObject.SetActive(false);
        _mainMenuPanel.Open();
    }

    private void SelectLanguage(Language language) {
        Localization.SetLanguage(language);
        UpdateButtons();
    }

    // Выбранный язык нажать нельзя, как и выбранную расу
    private void UpdateButtons() {
        _russianButton.interactable = Localization.Current != Language.Russian;
        _englishButton.interactable = Localization.Current != Language.English;
    }
}
