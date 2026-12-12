using System;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class Dialog
{
    public static nint Run(nint instance, byte[] template, nint owner, Func<nint, uint, nuint, object?, bool> procedure,
        object? parameter) =>
        User32.RunDialog(instance, template, owner, (dialog, message, wParam, _) => procedure(dialog, message, wParam, parameter) ? 1 : 0);
}
