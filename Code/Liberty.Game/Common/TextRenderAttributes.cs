namespace Liberty.Game.Common;

public class TextRenderAttributes
{
    public TextRenderAttributes()
    {
    }

    public TextRenderAttributes(byte newFlags, uint newColor)
    {
        Flags = newFlags;
        Color = newColor;
    }

    public TextRenderAttributes(bool newBold, bool newItalic, bool newUnderline, byte newFace, uint newColor)
    {
        Bold = (byte)(newBold ? 1 : 0);
        Italic = (byte)(newItalic ? 1 : 0);
        Underline = (byte)(newUnderline ? 1 : 0);
        Face = newFace;
        Color = newColor;
    }

    public void SetBold(bool newBold)
    {
        Bold = (byte)(newBold ? 1 : 0);
    }

    public void SetItalic(bool newItalic)
    {
        Italic = (byte)(newItalic ? 1 : 0);
    }

    public void SetUnderline(bool newUnderline)
    {
        Underline = (byte)(newUnderline ? 1 : 0);
    }

    public uint Value;

    public byte Flags { get => (byte)this.Value; set => this.Value = (this.Value & ~0xFFu) | value; }

    public uint Color { get => this.Value >> 8; set => this.Value = (this.Value & 0xFFu) | ((value & 0xFFFFFFu) << 8); }

    public byte Bold { get => (byte)(this.Value & 0x1); set => this.Value = (this.Value & ~0x1u) | ((uint)value & 0x1u); }

    public byte Italic { get => (byte)((this.Value >> 1) & 0x1); set => this.Value = (this.Value & ~0x2u) | (((uint)value & 0x1u) << 1); }

    public byte Underline { get => (byte)((this.Value >> 2) & 0x1); set => this.Value = (this.Value & ~0x4u) | (((uint)value & 0x1u) << 2); }

    public byte Face { get => (byte)((this.Value >> 3) & 0x1F); set => this.Value = (this.Value & ~0xF8u) | (((uint)value & 0x1Fu) << 3); }

    public byte R { get => (byte)(this.Value >> 8); set => this.Value = (this.Value & ~0xFF00u) | ((uint)value << 8); }

    public byte G { get => (byte)(this.Value >> 16); set => this.Value = (this.Value & ~0xFF0000u) | ((uint)value << 16); }

    public byte B { get => (byte)(this.Value >> 24); set => this.Value = (this.Value & ~0xFF000000u) | ((uint)value << 24); }

    public TextRenderAttributes Clone()
    {
        TextRenderAttributes copy = new();
        copy.Value = Value;
        return copy;
    }

    public void CopyFrom(TextRenderAttributes other)
    {
        Value = other.Value;
    }

    internal const uint ColorBits = 0xFFFFFF00;

    internal const uint FaceBits = 0xF8;

    internal const uint BoldBit = 1;

    internal const uint ItalicBit = 2;

    internal const uint UnderlineBit = 4;

    internal static readonly TextRenderAttributes s_initial = new(0, 0xFFFFFF);
}
