using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public class GuidePictureView : MonoBehaviour {
        private const float Box = 128f;

        [SerializeField]
        private Image _image;

        public void SetSprite(Sprite sprite) => _image.SetPixelIcon(sprite, Box);
    }
}
