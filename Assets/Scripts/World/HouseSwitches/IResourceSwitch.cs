using System.Collections.Generic;

// Приказ или прибор, которому нужны ресурсы
public interface IResourceSwitch {
    // Amount 0 — годится любое количество
    IReadOnlyList<ResourceData> Resources { get; }
}
