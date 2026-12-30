using System.Linq;
using CodeBase.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Инструменты «выломать» и «убрать хлам»: кнопки такие же, как у остальных, поэтому копируются с кнопки «сломать»
    public static class LootTools {
        public static void AddToggles(CommandView view) {
            LootConfig config = ServiceLocator.Container.Single<IConfigsProvider>().Survival.Loot;
            Toggle like = view.Toggles[JobType.Destroy];
            view.Toggles[JobType.Clean] = Copy(like, "Clean Toggle", "убрать хлам\n(g)", config.CleanIcon);
            view.Toggles[JobType.BreakDoor] = Copy(like, "Break Door Toggle", "выломать\n(b)", config.BreakIcon);
        }

        private static Toggle Copy(Toggle like, string name, string label, Sprite icon) {
            Toggle toggle = Object.Instantiate(like, like.transform.parent);
            toggle.name = name;
            toggle.transform.SetSiblingIndex(like.transform.GetSiblingIndex() + 1);
            toggle.GetComponentInChildren<TMP_Text>(true).SetLocalized(label);
            foreach (Image picture in toggle.GetComponentsInChildren<Image>(true).Where(i => i.name == "Icon" && icon != null)) {
                picture.sprite = icon;
            }

            return toggle;
        }
    }
}
