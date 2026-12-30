using UnityEngine;

namespace Survival {
    // Щепки или искры из-под удара: квадратики в несколько пикселей падают и пропадают
    public static class DoorChips {
        private const float Pixel = 1f / 32f, LifeTime = 0.5f;
        private const int Order = 20, HitCount = 8, BreakCount = 40;
        private static readonly Color WoodDark = new(0.33f, 0.22f, 0.15f), WoodLight = new(0.66f, 0.47f, 0.31f);
        private static readonly Color Metal = new(0.55f, 0.56f, 0.58f), Spark = new(1f, 0.8f, 0.4f);

        private static Material _material;

        public static void Play(Vector3 at, bool isMetal, bool isBroken) {
            ParticleSystem particles = new GameObject("DoorChips").AddComponent<ParticleSystem>();
            particles.Stop();
            particles.transform.position = at;
            ParticleSystem.MainModule main = particles.main;
            main.duration = LifeTime;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(LifeTime / 2f, LifeTime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, isBroken ? 5f : 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(2f * Pixel, (isBroken ? 5f : 3f) * Pixel);
            main.startColor = isMetal ? new ParticleSystem.MinMaxGradient(Metal, Spark) : new ParticleSystem.MinMaxGradient(WoodDark, WoodLight);
            main.gravityModifier = 0.9f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isBroken ? BreakCount : HitCount)) });
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = isBroken ? new Vector3(1.6f, 2.4f, 0f) : new Vector3(0.5f, 0.5f, 0f);
            shape.randomDirectionAmount = 1f;
            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            if (_material == null) {
                _material = new Material(Shader.Find("Sprites/Default"));
            }

            renderer.sharedMaterial = _material;
            renderer.sortingOrder = Order;
            particles.Play();
        }
    }
}
