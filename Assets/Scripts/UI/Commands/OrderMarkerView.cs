using System.Collections;
using UnityEngine;

namespace Settlers.UI.Commands {
    // Короткая вспышка в мире на месте приказа: видно, что клик засчитан или что туда не пройти
    public class OrderMarkerView : MonoBehaviour {
        private const float FrameTime = 0.07f;

        [SerializeField]
        private SpriteRenderer _renderer;

        [SerializeField]
        private Sprite[] _acceptedFrames, _refusedFrames;

        private Coroutine _animation;

        public void Play(Vector2 position, bool isAccepted) {
            gameObject.SetActive(true);
            transform.position = position;
            if (_animation != null) {
                StopCoroutine(_animation);
            }

            _animation = StartCoroutine(Animate(isAccepted ? _acceptedFrames : _refusedFrames));
        }

        private IEnumerator Animate(Sprite[] frames) {
            foreach (Sprite frame in frames) {
                _renderer.sprite = frame;
                yield return new WaitForSecondsRealtime(FrameTime);
            }

            _animation = null;
            gameObject.SetActive(false);
        }
    }
}
