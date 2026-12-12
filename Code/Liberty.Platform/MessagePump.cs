using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class MessagePump
{
    private static bool s_quit;
    private static int s_quitCode;

    public static bool Pump(out int exitCode)
    {
        if (s_quit)
        {
            exitCode = s_quitCode;
            return false;
        }
        GameWindow.BeforePump();
        while (User32.PeekMessageW(out Message message, 0, 0, 0, User32.PeekNoRemove))
        {
            if (User32.GetMessageW(out message, 0, 0, 0) == 0)
            {
                s_quit = true;
                s_quitCode = (int)message.WParam;
                exitCode = s_quitCode;
                return false;
            }
            if (GameWindow.FilterMessage(message))
            {
                continue;
            }
            User32.TranslateMessage(message);
            User32.DispatchMessageW(message);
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
            return User32.MsgWaitForMultipleObjects(1, native, 0, milliseconds, User32.QueueAllInput);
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
