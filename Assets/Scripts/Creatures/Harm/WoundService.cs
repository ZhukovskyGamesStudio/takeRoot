using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Рана — это недостающее здоровье. Заживает сама, быстрее всего на станции ухода
    public class WoundService : IWoundService, IUpdatable, IThoughtSource {
        private const float Interval = 1f, WoundedFrom = 0.08f;

        // За игровой час, сверх того, что затягивается само в HealthService
        private const float HealAsleep = 0.01f, HealInCare = 0.1f;
        private const float LimpAtWorst = 0.55f;
        private const string WoundedKey = "settler wounded";

        private readonly IUpdateService _update;
        private readonly IMoodService _mood;
        private readonly DangerClock _clock;
        private readonly DangerNews _news;
        private readonly ISharingService _sharing;
        private float _time;

        public event Action<AI.Settler, string> Wounded;

        public WoundService(IUpdateService update, IMoodService mood, INetworkService network, DangerClock clock, DangerNews news, ISharingService sharing) {
            _update = update;
            _mood = mood;
            _clock = clock;
            _news = news;
            _sharing = sharing;
            _sharing.Listen(WoundedKey, ReadWound);
            _mood.AddSource(this);
            if (network.IsHost) {
                _update.Register(this);
            }
        }

        public float GetSeverity(AI.Settler settler) {
            Settler_Needs needs = settler.Data.needs.Value;
            return needs.MaxHp <= 0 ? 0f : 1f - Mathf.Clamp01(needs.Hp / needs.MaxHp);
        }

        public bool IsWounded(AI.Settler settler) => GetSeverity(settler) >= WoundedFrom;

        public float GetSpeed(AI.Settler settler) => IsWounded(settler) ? Mathf.Lerp(1f, LimpAtWorst, GetSeverity(settler)) : 1f;

        public void Wound(AI.Settler settler, float severity, string cause) {
            if (settler.Data.Dead || AI.Settler.GlobalGodmode) {
                return;
            }

            Settler_Needs needs = settler.Data.needs.Value;
            bool wasWounded = IsWounded(settler);
            needs.Hp -= severity * needs.MaxHp;
            _mood.Remember(settler, cause, -8f, 12f);
            Wounded?.Invoke(settler, cause);
            _sharing.Tell(WoundedKey, writer => {
                writer.WriteReference(settler);
                writer.Write(cause);
            });
            if (needs.Hp <= 0f) {
                return;
            }

            CallForCare(needs);
            if (!wasWounded && IsWounded(settler)) {
                _news.TellAt(settler.transform.position, "Поднимите приоритет ухода: лечат другие поселенцы", NotificationType.Warning, "{0}: {1}. Раненый хромает, на станции ухода заживёт быстрее",
                    Localization.Get(settler.Data.names.Name), Localization.Get(cause));
            }
        }

        // Само здоровье приходит вместе с нуждами поселенца
        private void ReadWound(SharedReader reader) {
            AI.Settler settler = reader.ReadReference<AI.Settler>();
            if (settler != null) {
                Wounded?.Invoke(settler, reader.ReadString());
            }
        }

        // Раненый сам идёт на станцию ухода, как только опасность отстанет
        private static void CallForCare(Settler_Needs needs) {
            needs.CareData.currentCare = Mathf.Min(needs.CareData.currentCare, needs.CareData.lowCareThreshold * 0.9f);
        }

        public void Update() {
            _time += Time.deltaTime;
            if (_time < Interval) {
                return;
            }

            float hours = _clock.ToHours(_time);
            _time = 0f;
            IReadOnlyList<AI.Settler> settlers = ActiveObjects<AI.Settler>.All;
            for (int i = settlers.Count - 1; i >= 0; i--) {
                Heal(settlers[i], hours);
            }
        }

        private static void Heal(AI.Settler settler, float hours) {
            Settler_Needs needs = settler.Data?.needs?.Value;
            if (needs == null || needs.MaxHp <= 0 || settler.Data.Dead) {
                return;
            }

            if (needs.Hp <= 0f) {
                if (!AI.Settler.Immortal) {
                    settler.Die(AI.DeathCause.Hp);
                }

                return;
            }

            float speed = needs.CareData.isTakingCareOf ? HealInCare : needs.Energy.isSleeping ? HealAsleep : 0f;
            needs.Hp = Mathf.Min(needs.MaxHp, needs.Hp + speed * hours * needs.MaxHp);
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            if (IsWounded(settler)) {
                thoughts.Add(new Thought { Key = "болит рана", Value = -Mathf.Round(4f + 16f * GetSeverity(settler)) });
            }
        }

        public void Dispose() {
            _update.Unregister(this);
        }
    }
}
