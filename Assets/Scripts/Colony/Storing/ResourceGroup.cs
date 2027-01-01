using System.Collections.Generic;
using System.Linq;

// Виды ресурсов, которые обычно хранят вместе
public class ResourceGroup {
    private static readonly ResourceGroup[] Known = {
        new("сырьё", ResourceType.Planks, ResourceType.MetalScraps, ResourceType.Cloth, ResourceType.Wire, ResourceType.Microchip, ResourceType.Dirt),
        new("изделия", ResourceType.CleanedPlank, ResourceType.CleanedMetal, ResourceType.Handle, ResourceType.Hammer, ResourceType.Screwdriver),
        new("огород", ResourceType.Seeds, ResourceType.Fertilizer, ResourceType.Potato, ResourceType.MashedPotato, ResourceType.Beans, ResourceType.MashedBeans, ResourceType.SunflowerHead),
        new("топливо", ResourceType.Coal, ResourceType.Biofuel, ResourceType.Oil, ResourceType.EmptyBottle),
        new("артефакты", ResourceType.Artifact, ResourceType.ArtifactEmber, ResourceType.ArtifactFrost, ResourceType.ArtifactGlow, ResourceType.ArtifactCalm)
    };

    public string NameKey { get; }
    public IReadOnlyList<ResourceType> Types { get; }

    private ResourceGroup(string nameKey, params ResourceType[] types) {
        NameKey = nameKey;
        Types = types;
    }

    // Раскладывает виды по группам. Новый вид, который забыли сюда вписать, всё равно окажется в списке
    public static List<ResourceGroup> Split(IReadOnlyCollection<ResourceType> types) {
        ResourceType[] others = types.Where(t => !Known.Any(g => g.Types.Contains(t))).ToArray();
        return Known.Append(new ResourceGroup("прочее", others))
            .Select(g => new ResourceGroup(g.NameKey, g.Types.Where(types.Contains).ToArray()))
            .Where(g => g.Types.Count > 0)
            .ToList();
    }
}
