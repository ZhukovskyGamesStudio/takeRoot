using System;

[Serializable]
public enum ResourceType {
    None = 0,
    Planks = 1,
    MetalScraps = 2,
    CleanedPlank = 3,
    CleanedMetal = 4,
    Handle = 5,
    Hammer = 6,
    Potato = 7,
    MashedPotato = 8,
    Biofuel = 9,
    EmptyBottle = 10,
    Beans = 11,
    MashedBeans = 12,
    Screwdriver = 13,
    SunflowerHead = 14,
    Artifact = 15,
    Dirt = 16,
    Oil = 17,
    Fertilizer = 18,

    // Утепление и занавеси
    Cloth = 19,
    Wire = 20,
    Microchip = 21,
    Seeds = 22,
    Coal = 23,

    // Разные артефакты, у каждого своё действие
    ArtifactEmber = 24,
    ArtifactFrost = 25,
    ArtifactGlow = 26,
    ArtifactCalm = 27
}