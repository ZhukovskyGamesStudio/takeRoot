using AI;
using TMPro;

public static class LocalizationExtensions {
    // Для надписей, которые задаются из кода: переведутся сами и при смене языка
    public static void SetLocalized(this TMP_Text text, string key, params object[] args) {
        if (!text.TryGetComponent(out LocalizedText localized)) {
            localized = text.gameObject.AddComponent<LocalizedText>();
        }

        localized.Set(key, args);
    }

    public static void SetLocalized(this TMP_Text text, Phrase phrase) => text.SetLocalized("{0}", phrase);

    public static string GetNameKey(this ResourceType type) {
        return type switch {
            ResourceType.Planks => "доски",
            ResourceType.MetalScraps => "металлолом",
            ResourceType.CleanedPlank => "ровная доска",
            ResourceType.CleanedMetal => "металлическая деталь",
            ResourceType.Handle => "рукоять",
            ResourceType.Hammer => "молоток",
            ResourceType.Potato => "картофель",
            ResourceType.MashedPotato => "пюре из картошки",
            ResourceType.Biofuel => "биотопливо",
            ResourceType.EmptyBottle => "пустая бутылка",
            ResourceType.Beans => "красные бобы",
            ResourceType.MashedBeans => "пюре из бобов",
            ResourceType.Screwdriver => "отвёртка",
            ResourceType.SunflowerHead => "подсолнух",
            ResourceType.Artifact => "артефакт",
            ResourceType.Dirt => "земля",
            ResourceType.Oil => "масло",
            ResourceType.Fertilizer => "удобрения",
            ResourceType.Cloth => "ткань",
            ResourceType.Wire => "провода",
            ResourceType.Microchip => "микросхема",
            ResourceType.Seeds => "семена",
            ResourceType.Coal => "уголь",
            ResourceType.ArtifactEmber => "уголёк",
            ResourceType.ArtifactFrost => "студень",
            ResourceType.ArtifactGlow => "искра",
            ResourceType.ArtifactCalm => "рябь",
            _ => type.ToString()
        };
    }

    public static string GetNameKey(this Subrace subrace) {
        return subrace switch {
            Subrace.Chamomile => "Ромашка",
            Subrace.Succulent => "Суккулент",
            Subrace.Toster => "Тостер",
            Subrace.Lamp => "Лампа",
            _ => string.Empty
        };
    }

    public static string GetNameKey(this SettlerCondition condition) {
        return condition switch {
            SettlerCondition.Neutral => "Нейтральное",
            SettlerCondition.Sleep => "Сон",
            SettlerCondition.Breakdown => "Нервный срыв",
            SettlerCondition.Inspiration => "Вдохновение",
            _ => string.Empty
        };
    }

    public static string GetNameKey(this DeathCause cause) {
        return cause switch {
            DeathCause.Hunger => "не хватило воды или заряда",
            DeathCause.Care => "не хватило ухода",
            DeathCause.Hp => "смертельные раны",
            DeathCause.Cold => "холод",
            DeathCause.Overheat => "перегрев",
            DeathCause.Rust => "ржавчина",
            _ => "причина смерти неизвестна"
        };
    }
}
