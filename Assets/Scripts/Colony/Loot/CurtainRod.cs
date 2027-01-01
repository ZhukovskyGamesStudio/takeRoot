using System;
using UnityEngine;

namespace Survival {
    // Шторы на окне: сам предмет невидим, рисунок висит на стене отдельно. Сняли — остаётся голое окно
    public class CurtainRod : MonoBehaviour {
        private Action _takeDown;

        public void Init(Action takeDown) {
            _takeDown = takeDown;
            GetComponent<Health>().OnDeath += _takeDown;
        }

        private void OnDestroy() {
            GetComponent<Health>().OnDeath -= _takeDown;
        }
    }
}
