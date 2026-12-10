using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static unsafe class MessagePump
{
    private static bool quit;
    private static int quitCode;

    public static bool Pump(out int exitCode)
    {
        if (quit)
        {
            exitCode = quitCode;
            return false;
        }
        GameWindow.BeforePump();
        Message message;
        while (User32.PeekMessageW(&message, 0, 0, 0, User32.PeekNoRemove) != 0)
        {
            if (User32.GetMessageW(&message, 0, 0, 0) == 0)
            {
                quit = true;
                quitCode = (int)message.WParam;
                exitCode = quitCode;
                return false;
            }
            if (GameWindow.FilterMessage(message))
            {
                continue;
            }
            User32.TranslateMessage(&message);
            User32.DispatchMessageW(&message);
        }
        exitCode = 0;
        return true;
    }

    public static uint Wait(System.Threading.WaitHandle handle, uint milliseconds)
    {
        bool added = false;
        handle.SafeWaitHandle.DangerousAddRef(ref added);
        try
        {
            nint native = handle.SafeWaitHandle.DangerousGetHandle();
            return User32.MsgWaitForMultipleObjects(1, &native, 0, milliseconds, User32.QueueAllInput);
        }
        finally
        {
            if (added)
            {
                handle.SafeWaitHandle.DangerousRelease();
            }
        }
    }
}
