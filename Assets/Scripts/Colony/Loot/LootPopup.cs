using System.Collections;
using CodeBase.Services;
using GameResources;
using TMPro;
using UnityEngine;

namespace Survival {
    // Короткая надпись над предметом: без неё непонятно, что шкаф обыскали и в нём ничего не было
    public class LootPopup : MonoBehaviour {
        private const float Time = 1.6f, Rise = 0.8f, StepTime = 0.05f;
        private const int Order = 200;

        public static void Show(Vector3 at, string key) {
            Resource like = ServiceLocator.Container.Single<IConfigsProvider>().Get<ResourcesConfig>().ResourcesPrefabs[0];
            TextMeshPro text = Instantiate(like.GetComponentInChildren<TextMeshPro>(true), at, Quaternion.identity);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.pivot = Vector2.one / 2f;
            text.transform.position = at;
            text.sortingOrder = Order;
            text.SetLocalized(key);
            text.gameObject.AddComponent<LootPopup>().StartCoroutine(Fade(text));
        }

        private static IEnumerator Fade(TMP_Text text) {
            Vector3 start = text.transform.position;
            for (float time = 0f; time < Time; time += StepTime) {
                text.transform.position = start + Vector3.up * (Rise * time / Time);
                text.alpha = Mathf.Clamp01(2f * (1f - time / Time));
                yield return new WaitForSeconds(StepTime);
            }

            Destroy(text.gameObject);
        }
    }
}
