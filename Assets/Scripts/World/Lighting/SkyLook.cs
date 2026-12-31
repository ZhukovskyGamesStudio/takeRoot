using UnityEngine;

// Каким небо делают время года и погода
public struct SkyLook {
    public static readonly SkyLook Ordinary = new() { Tint = Color.white, Glow = Color.black };

    public Color Tint;

    // Светит и ночью: вторая луна
    public Color Glow;

    // Часы восхода и заката. Ноль — как в конфиге
    public float Sunrise, Sunset;

    public Color Paint(Color sky) {
        Color painted = sky * Tint;
        return new Color(Mathf.Max(painted.r, Glow.r), Mathf.Max(painted.g, Glow.g), Mathf.Max(painted.b, Glow.b), 1f);
    }

    // Рисунок суток в конфиге один, а зимой день короче: растягиваем ночь
    public float GetPartOfDay(float part, IngameTimeConfig config) {
        if (Sunset <= Sunrise) {
            return part;
        }

        const float hours = 24f;
        float rise = Sunrise / hours, set = Sunset / hours, configRise = config.DaytimeStartPercent, configSet = configRise + config.DaytimePercent;
        return part < rise ? part / rise * configRise
            : part < set ? Mathf.Lerp(configRise, configSet, (part - rise) / (set - rise))
            : Mathf.Lerp(configSet, 1f, (part - set) / (1f - set));
    }
}
