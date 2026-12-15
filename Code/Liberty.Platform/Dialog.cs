using System;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class Dialog
{
    public static nint Run(nint instance, byte[] template, nint owner, Func<nint, uint, nuint, bool> procedure) =>
        User32.RunDialog(instance, template, owner, (dialog, message, wParam, _) => procedure(dialog, message, wParam) ? 1 : 0);
}
