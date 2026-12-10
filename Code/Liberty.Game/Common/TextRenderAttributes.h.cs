
namespace Liberty.Game.Common;

public partial class TextRenderAttributes : IClone<TextRenderAttributes>
{
    public TextRenderAttributes()
    {
    }

    public TextRenderAttributes(byte new_flags, uint new_color)
    {
        flags = new_flags;
        color = new_color;
    }

    public TextRenderAttributes(bool new_bold, bool new_italic, bool new_underline, byte new_face, uint new_color)
    {
        bold_ = (byte)(new_bold ? 1 : 0);
        italic_ = (byte)(new_italic ? 1 : 0);
        underline_ = (byte)(new_underline ? 1 : 0);
        face = new_face;
        color = new_color;
    }

    public void set_bold(bool new_bold)
    {
        bold_ = (byte)(new_bold ? 1 : 0);
    }

    public void set_italic(bool new_italic)
    {
        italic_ = (byte)(new_italic ? 1 : 0);
    }

    public void set_underline(bool new_underline)
    {
        underline_ = (byte)(new_underline ? 1 : 0);
    }

    public uint value;
    public byte flags { get => (byte)this.value; set => this.value = (this.value & ~0xFFu) | value; }
    public uint color { get => this.value >> 8; set => this.value = (this.value & 0xFFu) | ((value & 0xFFFFFFu) << 8); }

    public byte bold_ { get => (byte)(this.value & 0x1); set => this.value = (this.value & ~0x1u) | ((uint)value & 0x1u); }
    public byte italic_ { get => (byte)((this.value >> 1) & 0x1); set => this.value = (this.value & ~0x2u) | (((uint)value & 0x1u) << 1); }
    public byte underline_ { get => (byte)((this.value >> 2) & 0x1); set => this.value = (this.value & ~0x4u) | (((uint)value & 0x1u) << 2); }
    public byte face { get => (byte)((this.value >> 3) & 0x1F); set => this.value = (this.value & ~0xF8u) | (((uint)value & 0x1Fu) << 3); }

    public byte unused00 { get => (byte)this.value; set => this.value = (this.value & ~0xFFu) | value; }
    public byte r { get => (byte)(this.value >> 8); set => this.value = (this.value & ~0xFF00u) | ((uint)value << 8); }
    public byte g { get => (byte)(this.value >> 16); set => this.value = (this.value & ~0xFF0000u) | ((uint)value << 16); }
    public byte b { get => (byte)(this.value >> 24); set => this.value = (this.value & ~0xFF000000u) | ((uint)value << 24); }

    public byte[] unknown05 = new byte[3];

    public TextRenderAttributes Clone()
    {
        TextRenderAttributes copy = new();
        copy.value = value;
        return copy;
    }

    public void CopyFrom(TextRenderAttributes other)
    {
        value = other.value;
    }
}
