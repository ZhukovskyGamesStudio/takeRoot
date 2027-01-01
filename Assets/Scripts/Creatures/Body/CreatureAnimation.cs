using System;
using UnityEngine;

namespace Survival {
    public enum CreatureAnim {
        Idle,
        Walk,
        Run,
        Eat,
        Sleep,
        Fly,
        Sniff,
        Roar,
        Strike
    }

    [Serializable]
    public class CreatureAnimation {
        public CreatureAnim Anim;
        public Sprite[] Frames;

        // Секунд на кадр, а у ходьбы и бега — клеток: иначе лапы скользят по земле
        public float FrameStep = 0.35f;
        public bool IsByDistance => Anim is CreatureAnim.Walk or CreatureAnim.Run;
    }
}
