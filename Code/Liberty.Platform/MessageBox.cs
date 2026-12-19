using System;
using System.Runtime.InteropServices;

namespace Liberty.Platform;

[Flags]
public enum MessageBoxStyle : uint
{
    Ok = 0x0,
    YesNo = 0x4,
    IconQuestion = 0x20,
    IconExclamation = 0x30,
    SetForeground = 0x10000,
}

public enum DialogResult
{
    None = 0,
    Ok = 1,
    Cancel = 2,
    Yes = 6,
    No = 7,
}

public static partial class MessageBox
{
    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial DialogResult Show(nint owner, string? text, string? caption, MessageBoxStyle style);
}
