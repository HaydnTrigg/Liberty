using System;

namespace Liberty.Platform;

public sealed class WindowHandlers(WindowMessageHandler? message, KeyMessageHandler? keyMessage, Action? beforePump)
{
    public WindowMessageHandler? Message { get; } = message;

    public KeyMessageHandler? KeyMessage { get; } = keyMessage;

    public Action? BeforePump { get; } = beforePump;
}
