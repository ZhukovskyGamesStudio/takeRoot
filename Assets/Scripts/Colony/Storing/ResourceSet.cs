using System;
using System.Collections.Generic;
using System.Linq;

// Набор видов ресурсов одним числом: так его дёшево сравнивать и слать второму игроку
public readonly struct ResourceSet : IEquatable<ResourceSet> {
    public readonly ulong Bits;

    public static ResourceSet None => new(0UL);
    public static ResourceSet All => new(ulong.MaxValue);

    public ResourceSet(ulong bits) {
        Bits = bits;
    }

    public static ResourceSet Of(IEnumerable<ResourceType> types) => new(types.Aggregate(0UL, (bits, type) => bits | GetBit(type)));

    public bool Contains(ResourceType type) => (Bits & GetBit(type)) != 0UL;
    public ResourceSet With(ResourceSet other) => new(Bits | other.Bits);
    public ResourceSet Without(ResourceSet other) => new(Bits & ~other.Bits);

    public bool Equals(ResourceSet other) => Bits == other.Bits;
    public override bool Equals(object other) => other is ResourceSet set && Equals(set);
    public override int GetHashCode() => Bits.GetHashCode();

    private static ulong GetBit(ResourceType type) => 1UL << (int)type;
}
