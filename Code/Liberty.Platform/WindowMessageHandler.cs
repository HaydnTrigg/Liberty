namespace Liberty.Platform;

public delegate bool WindowMessageHandler(WindowMessage message, nuint wParam, nint lParam, out nint result);
