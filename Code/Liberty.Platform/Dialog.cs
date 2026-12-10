using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static unsafe class Dialog
{
    private static Func<nint, uint, nuint, object?, bool>? procedure;
    private static object? parameter;

    public static nint Run(nint instance, byte[] template, nint owner, Func<nint, uint, nuint, object?, bool> procedure,
        object? parameter)
    {
        Dialog.procedure = procedure;
        Dialog.parameter = parameter;
        nint result;
        fixed (byte* bytes = template)
        {
            result = User32.DialogBoxIndirectParamW(instance, bytes, owner, &DialogProcedure, 0);
        }
        Dialog.procedure = null;
        Dialog.parameter = null;
        return result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DialogProcedure(nint dialog, uint message, nuint wParam, nint lParam)
    {
        return procedure != null && procedure(dialog, message, wParam, parameter) ? 1 : 0;
    }
}

public sealed class DialogTemplate
{
    public const uint ModalStyle = 0x40 | 0x80 | 0x80000000 | 0x10000000 | 0x00C00000;

    private const uint Child = 0x40000000 | 0x10000000;
    private const uint TabStop = 0x00010000;
    private const uint Group = 0x00020000;

    private const ushort ButtonClass = 0x80;
    private const ushort StaticClass = 0x82;

    private readonly uint style;
    private readonly short x, y, width, height;
    private readonly string caption;
    private readonly ushort fontSize;
    private readonly string font;
    private readonly List<(uint Style, short X, short Y, short Width, short Height, ushort Id, ushort Class, string Text)> controls = [];

    public DialogTemplate(uint style, short x, short y, short width, short height, string caption, ushort fontSize, string font)
    {
        this.style = style;
        this.x = x;
        this.y = y;
        this.width = width;
        this.height = height;
        this.caption = caption;
        this.fontSize = fontSize;
        this.font = font;
    }

    public DialogTemplate DefaultPushButton(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | TabStop | 0x1 , x, y, width, height, id, ButtonClass, text);

    public DialogTemplate PushButton(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | TabStop , x, y, width, height, id, ButtonClass, text);

    public DialogTemplate Button(string text, ushort id, uint buttonStyle, short x, short y, short width, short height) =>
        Add(Child | buttonStyle, x, y, width, height, id, ButtonClass, text);

    public DialogTemplate LeftText(string text, ushort id, short x, short y, short width, short height) =>
        Add(Child | Group , x, y, width, height, id, StaticClass, text);

    private DialogTemplate Add(uint controlStyle, short x, short y, short width, short height, ushort id, ushort windowClass, string text)
    {
        controls.Add((controlStyle, x, y, width, height, id, windowClass, text));
        return this;
    }

    public byte[] ToArray()
    {
        MemoryStream stream = new();
        BinaryWriter writer = new(stream);
        writer.Write(style);
        writer.Write(0u);
        writer.Write((ushort)controls.Count);
        writer.Write(x);
        writer.Write(y);
        writer.Write(width);
        writer.Write(height);
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        WriteText(writer, caption);
        writer.Write(fontSize);
        WriteText(writer, font);
        foreach ((uint controlStyle, short controlX, short controlY, short controlWidth, short controlHeight, ushort id, ushort windowClass, string text) in controls)
        {
            while (stream.Length % 4 != 0)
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
            writer.Write((ushort)0xFFFF);
            writer.Write(windowClass);
            WriteText(writer, text);
            writer.Write((ushort)0);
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
