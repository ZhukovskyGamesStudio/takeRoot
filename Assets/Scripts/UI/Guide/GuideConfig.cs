using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Справочник: окно, тексты страниц на двух языках и картинки к ним
    [CreateAssetMenu(fileName = "GuideConfig", menuName = "Scriptable Objects/GuideConfig")]
    public class GuideConfig : ScriptableObject {
        [field: SerializeField]
        public GuideView View { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Разделы, страницы и их порядок. Как писать, сказано в начале самого файла")]
        public TextAsset Russian { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Те же страницы на английском: порядок и картинки берутся из русского файла")]
        public TextAsset English { get; private set; }

        [SerializeField]
        [Tooltip("Ищутся по имени спрайта. Иконки построек и ресурсов сюда класть не нужно")]
        private List<Sprite> _pictures = new();

        public Sprite GetPicture(string name) => _pictures.FirstOrDefault(p => p != null && string.Equals(p.name, name, System.StringComparison.OrdinalIgnoreCase));
    }
}
