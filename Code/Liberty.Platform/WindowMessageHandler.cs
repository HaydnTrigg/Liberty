namespace Liberty.Platform;

public delegate bool WindowMessageHandler(nint window, uint message, long wParam, long lParam, ref long result);
