using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Один вид существ. Чем виды отличаются, записано здесь, поведение у всех собирает BTRoot_Creature
    [CreateAssetMenu(fileName = "CreatureConfig", menuName = "Scriptable Objects/Survival/CreatureConfig")]
    public class CreatureConfig : ScriptableObject {
        public CreatureKind Kind;

        // Русский ключ перевода
        public string Name;

        // Кончится — уйдёт с карты насовсем
        public int Health = 100;

        [Header("Ходьба, клеток в секунду")]
        public float WalkSpeed = 1.5f;
        public float RunSpeed = 3f;
        public bool IsFlying;

        // Под тяжёлым проваливается ловушка, а большому тесно на крыльце и в калитке
        public bool IsHeavy;
        public bool IsBig;
        public HouseVisits EntersHouses;

        [Header("Зрение и слух, клетки")]
        public float SenseInterval = 0.4f;
        public float SightInLight = 8f;
        public float SightInDark = 5f;

        // Кто не двигается, того замечают только отсюда
        public float StillInLight = 4f;
        public float StillInDark = 2f;

        // Во сколько раз дальше или ближе обычного слышит
        public float Hearing = 1f;
        public float HearingAsleep = 0.4f;

        // С такого расстояния тянет на свет в окнах и на приманку. 0 — не тянет
        public float LampRadius;
        public float BaitRadius;

        [Header("Страх")]
        // Ближе этого убегает от поселенца. 0 — не боится
        public float FearRadius;
        public List<CreatureKind> Fears = new();
        public float FearOfKinds = 9f;
        public Vector2 FleeDistance = new(12f, 22f);

        // На кого оборачивается, не бросая места
        public List<CreatureKind> Watches = new();
        public bool WatchesSettlers;
        public float AlertSeconds = 3f;

        [Header("Распорядок, игровые часы")]
        // Одинаковые — не спит
        public float WakeHour = 7f;
        public float SleepHour = 21f;
        public bool IsHibernating;
        public float NapEvery;
        public float NapHours;

        // Спать ложится там, где теплее и светит солнце
        public bool IsWarmthLover;

        [Header("Где бродит")]
        // Пусто — куда угодно вокруг своего места
        public List<PlaceKind> Places = new();
        public float RoamRadius = 40f;

        // Весной, отощав, ходит дальше и заглядывает на грядки. 0 — голодных вёсен не бывает
        public float HungryRoamRadius;
        public Vector2 RestSeconds = new(8f, 25f);

        [Range(0f, 1f)]
        public float EatChance = 0.5f;

        // Первые дни к дому поселенцев не подходит
        public int ShyDays;
        public float ShyDistance = 45f;

        [Header("Стая")]
        public Vector2Int FlockSize = Vector2Int.one;
        public float FlockSpread = 2.5f;

        // Сколько стай в городе сначала, больше верхнего не бывает
        public Vector2Int Flocks;
        public int FromDay = 1;

        // Через столько часов с края карты приходят новые
        public Vector2 ArrivalHours = new(12f, 36f);

        [Header("Повадки")]
        // Осмотревшись у чужого окна, стучит и может вынести дверь
        [Range(0f, 1f)]
        public float DoorBreakChance;
        public bool IsKnocking;
        public float LingerSeconds = 5f;
        public float IgnoreSeconds = 25f;
        public float TrapHours = 2f;
        public float BaitHours = 3f;
        public AttackConfig Attack = new();
        public HomeConfig Home = new();

        [Header("Грязь на полах: чем пачкает и во сколько раз чаще поселенца")]
        public FilthKind Filth = FilthKind.Prints;
        public float Untidiness = 2f;

        [Header("Рисунки")]
        public Sprite Icon;
        public Material Material;
        public bool IsDrawnLookingLeft;
        public Rect ClickArea = new(-0.5f, 0f, 1f, 1f);
        public Sprite Track, SideTrack, Claw;
        public Sprite[] Snore;
        public Vector2 Ear;

        // Если не нарисована вместе с телом. У летающих видна только в полёте
        public Sprite Shadow;

        // Последним: этот список собирает Tools/ArtGeneration/creature_frames.py по именам файлов
        public List<CreatureCoat> Coats = new();

        // У каждого свой окрас, одинаковый у обоих игроков
        // Со сдвигом по рядам, иначе в толпе за каждым шёл бы такой же
        public CreatureCoat GetCoat(int number) => Coats.Count == 0 ? null : Coats[(number + number / Coats.Count) % Coats.Count];
        public bool IsSleeper => !Mathf.Approximately(WakeHour, SleepHour) || NapEvery > 0f;
    }

    public enum HouseVisits {
        Never,
        ChasingHungry,
        Chasing,
        Always
    }

    [Serializable]
    public class AttackConfig {
        // Нападает первым. Иначе отвечает, только если FightsBack
        public bool IsFirst;
        public bool FightsBack;

        // Обходят стороной, пока спокоен и когда рассержен. 0 — не боятся
        public float Menace;
        public float AngryMenace;

        // Сначала принюхивается, потом рычит. 0 — без предупреждения
        public float SniffSeconds;
        public float RoarSeconds;
        public float ChaseRadius = 9f;
        public float LoseRadius = 17f;
        public float ChaseSeconds = 12f;
        public float CalmSeconds = 4f;

        // После удара столько не обращает внимания на поселенцев
        public float SatedSeconds = 40f;

        // А этого поселенца столько не замечает никто: толпа убивала одного на месте
        public float SpareSeconds = 45f;

        // Докуда достаёт: вбок от середины и вверх-вниз
        public float Reach = 1.2f;
        public Vector2 ReachHeight = new(-1.2f, 1.2f);

        // Насколько сбоку от жертвы встаёт, чтобы ударить. 0 — подходит вплотную
        public float StrikeDistance;

        // Сначала подбегает и только потом замахивается. Иначе замахивается в прыжке
        public bool RunsUp;
        public float SwingSeconds;
        public float StrikeSeconds = 0.5f;

        [Range(0f, 1f)]
        public float Wound = 0.2f;

        // Русский ключ мысли
        public string WoundCause;
        public int KnockDistance;
    }

    [Serializable]
    public class HomeConfig {
        public bool IsInHouse;

        // Беспокойство: на единице ищет другой дом
        public float UnrestOfNoise = 0.1f;
        public float UnrestOfFarMeal = 0.25f;
        public float FarMealDistance = 35f;
        public float UnrestPerHour = 0.06f;
        public float CalmPerDay = 0.1f;
    }
}
