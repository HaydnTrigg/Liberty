using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Liberty.Engine.Thorn;

public struct PropertySet<TProperty> where TProperty : struct, Enum
{
    private uint _bits;

    public static PropertySet<TProperty> All => new() { _bits = uint.MaxValue };

    public readonly bool IsEmpty => _bits == 0;

    public readonly bool Contains(TProperty property) => (_bits & BitOf(property)) != 0;

    public void Add(TProperty property) => _bits |= BitOf(property);

    public void Remove(TProperty property) => _bits &= ~BitOf(property);

    public override readonly string ToString() => _bits.ToString("X8", CultureInfo.InvariantCulture);

    private static uint BitOf(TProperty property) => 1u << Unsafe.BitCast<TProperty, int>(property);
}
