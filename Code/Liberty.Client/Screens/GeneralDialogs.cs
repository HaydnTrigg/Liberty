using System.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public static class GeneralDialogs
{
    public static void OpenNetworkOperation(StringId ids)
    {
        if (WindowManager.FindByType("NN_NetworkOperation") != null)
        {
            return;
        }

        NeuroNetNetworkOperation? dialog = (NeuroNetNetworkOperation?)
            WindowManager.CreateWindow("NN_NetworkOperation", "NN_NetworkOperation", null, null);
        if (dialog != null)
        {
            ShowDialogAtOrigin(dialog);
            if (dialog.Text != null)
            {
                dialog.Text.ReplaceTextIds(ids);
            }
            dialog.CaptureMouse();
        }
    }

    public static void CloseNetworkOperation()
    {
        NeuroNetNetworkOperation? dialog = (NeuroNetNetworkOperation?)WindowManager.FindByType("NN_NetworkOperation");
        if (dialog != null)
        {
            dialog.Close();
        }
    }

    public static bool IsNetworkOperationOpen()
    {
        return WindowManager.FindByType("NN_NetworkOperation") != null;
    }

    public static void OpenError(StringId ids, Window3D? parent)
    {
        if (WindowManager.FindByType("NN_Error") != null)
        {
            return;
        }

        NeuroNetError? dialog = CreateError(parent);
        if (dialog != null)
        {
            if (dialog.Text != null)
            {
                dialog.Text.ReplaceTextIds(ids);
            }
            dialog.CaptureMouse();
        }
    }

    public static Window3D? GetError()
    {
        return WindowManager.FindByType("NN_Error");
    }

    public static void ShowError(StringId ids, bool online)
    {
        OpenError(ids, null);

        int exitCode = 0;
        while (WindowManager.FindByType("NN_Error") != null)
        {
            global::System.Threading.Thread.Sleep(10);
            if (!ClientMain.PumpMessages(ref exitCode))
            {
                break;
            }
            if (online)
            {
                if (ClientMain.HasServer)
                {
                    ClientMain.Server.Update();
                }
            }
            else
            {
                RunPermission.WaitForClient();
            }
            WindowManager.Update(FrameTiming.GetDelta());
            if (DisplayManager.BeginScene())
            {
                WindowManager.Draw();
                DisplayManager.EndScene();
                DisplayManager.SwapBuffers();
            }
            if (!online)
            {
                RunPermission.GiveServer();
            }
        }
    }

    public static bool AskText(StringId ids, ref string text)
    {
        global::System.Runtime.CompilerServices.StrongBox<PromptAnswer> answer = new(PromptAnswer.No);
        StringBuilder enteredText = new(text);
        NeuroNetPrompt? prompt = OpenPrompt(PromptKind.TextEntry);
        if (prompt != null)
        {
            prompt.SetText(ids, TextStyle.Dialog);
            if (prompt.EditBox != null)
            {
                prompt.EditBox.SetText(text);
            }
            prompt.EnteredText = enteredText;
            prompt.Answer = answer;
            prompt.CaptureMouse();
        }

        bool waited = WaitForPrompt();
        text = enteredText.ToString();
        if (!waited)
        {
            return false;
        }
        return answer.Value == PromptAnswer.Yes;
    }

    public static bool AskYesNo(StringId ids)
    {
        global::System.Runtime.CompilerServices.StrongBox<PromptAnswer> answer = new(PromptAnswer.No);
        NeuroNetPrompt? prompt = OpenPrompt(PromptKind.YesNo);
        if (prompt != null)
        {
            prompt.SetText(ids, TextStyle.DialogSmall);
            prompt.Answer = answer;
            prompt.CaptureMouse();
        }

        if (!WaitForPrompt())
        {
            return false;
        }
        return answer.Value == PromptAnswer.Yes;
    }

    public static bool AskChoice(RenderDisplayList text, RenderDisplayList firstChoice, RenderDisplayList secondChoice, ref int choice)
    {
        global::System.Runtime.CompilerServices.StrongBox<PromptAnswer> answer = new(PromptAnswer.No);
        NeuroNetPrompt? prompt = OpenPrompt(PromptKind.Choice);
        if (prompt != null)
        {
            prompt.SetText(text, TextStyle.DialogSmall);
            prompt.Answer = answer;
            prompt.SetChoice(0, firstChoice);
            prompt.SetChoice(1, secondChoice);
            prompt.CaptureMouse();
        }

        if (!WaitForPrompt())
        {
            return false;
        }

        if (answer.Value == PromptAnswer.No)
        {
            return false;
        }
        if (answer.Value == PromptAnswer.FirstChoice)
        {
            choice = 0;
        }
        else if (answer.Value == PromptAnswer.SecondChoice)
        {
            choice = 1;
        }
        return true;
    }

    public static void OpenBlocking()
    {
        if (WindowManager.FindByType("BlockingDialog") != null)
        {
            return;
        }

        BlockingDialog? dialog = (BlockingDialog?)
            WindowManager.CreateWindow("BlockingDialog", "BlockingDialog", null, null);
        if (dialog != null)
        {
            ShowDialogAtOrigin(dialog);
            dialog.CaptureMouse();
        }
    }

    public static void CloseBlocking()
    {
        BlockingDialog? dialog = (BlockingDialog?)WindowManager.FindByType("BlockingDialog");
        if (dialog != null)
        {
            if (Letterbox.IsOn())
            {
                dialog.MouseShownBeforePause = false;
            }
            NeuroNetPause.Resume(dialog.MouseShownBeforePause);
            dialog.ReleaseMouse();
            WindowManager.Destroy(dialog);
        }
    }

    internal static NeuroNetError? CreateError(Window3D? parent)
    {
        NeuroNetError? dialog = (NeuroNetError?)WindowManager.CreateWindow("NN_Error", "NN_Error", parent, null);
        if (dialog != null)
        {
            ShowDialogAtOrigin(dialog);
        }
        return dialog;
    }

    internal static NeuroNetPrompt? OpenPrompt(PromptKind kind)
    {
        Window3D? window = WindowManager.FindByType("NN_Prompt");
        if (window == null)
        {
            window = WindowManager.CreateWindow("NN_Prompt", "NN_Prompt", null, new PromptSetup(kind));
        }
        NeuroNetPrompt? prompt = (NeuroNetPrompt?)window;
        if (prompt != null)
        {
            ShowDialogAtOrigin(prompt);
        }
        return prompt;
    }

    internal static bool WaitForPrompt()
    {
        int exitCode = 0;
        while (WindowManager.FindByType("NN_Prompt") != null)
        {
            global::System.Threading.Thread.Sleep(10);
            FrameTiming.Update();
            if (!ClientMain.PumpMessages(ref exitCode))
            {
                return false;
            }
            RunPermission.WaitForClient();
            double deltaTime = FrameTiming.GetDelta();
            WindowManager.Update(deltaTime);
            if (ClientMain.CurrentEnvironment != null)
            {
                ClientMain.CurrentEnvironment.Update((float)deltaTime);
            }
            RunPermission.GiveServer();
        }
        return true;
    }

    internal const uint DialogZOrder = 110;

    internal const uint DialogLayer = 6;

    internal const StringId IdsNetworkOperation = (StringId)0x736;

    internal const StringId IdsOkTip = (StringId)3400;

    internal const float PromptTextWidth = 0.7f;

    internal const float PromptTextHeight = 0.15f;

    internal const float PromptTextX = -0.35f;

    internal const float PromptTextY = 0.12f;

    internal const float PromptEditWidth = 0.6f;

    internal const float PromptEditHeight = 0.03f;

    internal const float PromptEditX = -0.3f;

    internal const float PromptEditY = -0.015f;

    internal static readonly Vector s_origin = new(0.0f, 0.0f, 0.0f);

    internal static void ShowDialogAt(WindowControl dialog, Vector offset)
    {
        dialog.SetOffset(offset);
        dialog.MoveTo(dialog.Transform.Translation);
    }

    internal static void ShowDialogAtOrigin(WindowControl dialog)
    {
        dialog.ShowAt(s_origin);
    }
}
