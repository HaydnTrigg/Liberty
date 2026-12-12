using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Rational
{
    public uint Numerator;
    public uint Denominator;
}
