using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public sealed unsafe class DialogTemplate
{
    public const uint ModalStyle = 0x40 | 0x80 | 0x80000000 | 0x10000000 | 0x00C00000;

    private const uint Child = 0x40000000 | 0x10000000;

    private const uint TabStop = 0x00010000;

    private const uint Group = 0x00020000;

    private const uint DefaultPushButtonStyle = 0x1;

    private const uint AutoCheckBoxStyle = 0x3;

    private const uint LeftTextStyle = 0x100;

    private const ushort ButtonClass = 0x80;

    private const ushort StaticClass = 0x82;

    private const ushort NoMenu = 0;

    private const ushort DialogClass = 0;

    private const ushort NoCreationData = 0;

    private const ushort ClassAtomPrefix = 0xFFFF;

    private readonly uint _style;
    private readonly short _x, _y, _width, _height;
    private readonly string _caption;
    private readonly ushort _fontSize;
    private readonly string _font;
    private readonly List<(uint Style, short X, short Y, short Width, short Height, ushort Id, ushort Class, string Text)> _controls = [];

    private static Func<nint, WindowMessage, nuint, bool>? s_procedure;

    public DialogTemplate(uint style, short x, short y, short width, short height, string caption, ushort fontSize, string font)
    {
        _style = style;
        _x = x;
        _y = y;
        _width = width;
        _height = height;
        _caption = caption;
        _fontSize = fontSize;
        _font = font;
    }

    public DialogTemplate DefaultPushButton(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | TabStop | DefaultPushButtonStyle, x, y, width, height, id, ButtonClass, text);

    public DialogTemplate PushButton(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | TabStop, x, y, width, height, id, ButtonClass, text);

    public DialogTemplate LeftCheckBox(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | TabStop | AutoCheckBoxStyle | LeftTextStyle, x, y, width, height, id, ButtonClass, text);

    public DialogTemplate LeftText(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | Group, x, y, width, height, id, StaticClass, text);

    private DialogTemplate Add(uint controlStyle, short x, short y, short width, short height, ushort id, ushort windowClass, string text)
    {
        _controls.Add((controlStyle, x, y, width, height, id, windowClass, text));
        return this;
    }

    public DialogResult Run(nint owner, Func<nint, WindowMessage, nuint, bool> procedure)
    {
        s_procedure = procedure;
        nint result;
        fixed (byte* bytes = ToArray())
        {
            result = User32.DialogBoxIndirectParamW(Kernel32.GetModuleHandleW(null), bytes, owner, &Procedure, 0);
        }
        s_procedure = null;
        return (DialogResult)result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Procedure(nint dialog, WindowMessage message, nuint wParam, nint lParam) =>
        s_procedure != null && s_procedure(dialog, message, wParam) ? 1 : 0;

    private byte[] ToArray()
    {
        MemoryStream stream = new();
        BinaryWriter writer = new(stream);
        writer.Write(_style);
        writer.Write(0u);
        writer.Write((ushort)_controls.Count);
        writer.Write(_x);
        writer.Write(_y);
        writer.Write(_width);
        writer.Write(_height);
        writer.Write(NoMenu);
        writer.Write(DialogClass);
        WriteText(writer, _caption);
        writer.Write(_fontSize);
        WriteText(writer, _font);
        foreach ((uint controlStyle, short controlX, short controlY, short controlWidth, short controlHeight, ushort id, ushort windowClass, string text) in _controls)
        {
            while (stream.Length % sizeof(uint) != 0)
            {
                writer.Write((byte)0);
            }
            writer.Write(controlStyle);
            writer.Write(0u);
            writer.Write(controlX);
            writer.Write(controlY);
            writer.Write(controlWidth);
            writer.Write(controlHeight);
            writer.Write(id);
            writer.Write(ClassAtomPrefix);
            writer.Write(windowClass);
            WriteText(writer, text);
            writer.Write(NoCreationData);
        }
        writer.Flush();
        return stream.ToArray();
    }

    private static void WriteText(BinaryWriter writer, string text)
    {
        foreach (char character in text)
        {
            writer.Write((ushort)character);
        }
        writer.Write((ushort)0);
    }
}
