// Отладочные переключатели, о которых знают и нижние части кода. Включает их AdminManager
public static class DevFlags {
    public static bool IsFakeOnline { get; set; }
    public static bool IsUnfogingDisabled { get; set; }
    public static bool IsInstaBuild { get; set; }
    public static bool IsHumanBuildingsBuildable { get; set; }
    public static bool FogHControls { get; set; }
}
