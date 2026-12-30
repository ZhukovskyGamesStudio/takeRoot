using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ResearchConfig", menuName = "Scriptable Objects/ResearchConfig")]
public class ResearchConfig : ScriptableObject {
    public List<ResearchData> Researches;
}

[Serializable]
public class ResearchData {
    public string DisplayName;
    [TextArea]
    public string Description;
    public Research Id;
    public int Price;
    public List<SpriteAndName> Rewards;
    public List<Research> Requirements;

    public bool IsDisabled;

    // Чьё это направление и место в дереве: столбец и строка сверху
    public ResearchBranch Branch;
    public Vector2Int Cell;
    
    [HideInInspector]
    public bool Researchable;
}

[Serializable]
public class SpriteAndName {
    public string Name;
    public Sprite Sprite;
}

public enum ResearchBranch {
    Common,
    Plants,
    Robots
}

public enum Research {
    None,
    HomemadeInstruments,
    MaterialsProcessing,
    AdvancedResearches,
    ArtifactsDetector,
    TimeStopper,
    HomemadeSanitary,
    TubeCooler,
    TubeDistiller,
    Waterers,
    HouseLamp,
    RestPlace,
    SettlersCare,
    Cultivation,
    ChemicalProcessing,
    BioFuel,
    BioGenerator,
    Lubricant,
    Fertilizers,
    RestPlace2Flowers,
    RestPlace2Robots,
    SettlersCare2,
    Sprouting = 22,
    PhytoLamp = 23,
    RobotRepair = 25,
    ChargingDock = 26,
    Ventilation = 27,
    ArtifactShowcase = 29,
    Traps = 30,
    OwnWater = 32
}