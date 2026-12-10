
namespace Liberty.Client;
using static Liberty.Client.NN_GeneralDialogs_cpp;

public static partial class Globals
{
    public static void NN_GeneralDialogs_OpenNetworkOperation(uint ids)
    {
        if (Win3D_FindByType("NN_NetworkOperation") != null)
        {
            return;
        }

        NN_NetworkOperation? dialog = (NN_NetworkOperation?)
            Win3D_CreateWindow("NN_NetworkOperation", "NN_NetworkOperation", null, 0);
        if (dialog != null)
        {
            PlaceDialog(dialog);
            if (dialog.text != null)
            {
                dialog.text.set_text_resource(ids);
            }
            dialog.capture_mouse();
        }
    }

    public static void NN_GeneralDialogs_CloseNetworkOperation()
    {
        NN_NetworkOperation? dialog = (NN_NetworkOperation?)Win3D_FindByType("NN_NetworkOperation");
        if (dialog != null)
        {
            dialog.close();
        }
    }

    public static bool NN_GeneralDialogs_IsNetworkOperationOpen()
    {
        return Win3D_FindByType("NN_NetworkOperation") != null;
    }

    public static void NN_GeneralDialogs_OpenError(uint ids, Win3D? parent)
    {
        if (Win3D_FindByType("NN_Error") != null)
        {
            return;
        }

        NN_Error? dialog = CreateError(parent);
        if (dialog != null)
        {
            if (dialog.title != null)
            {
                dialog.title.hide();
            }
            if (dialog.text != null)
            {
                dialog.text.set_text_resource(ids);
            }
            dialog.capture_mouse();
        }
    }

    public static Win3D? NN_GeneralDialogs_GetError()
    {
        return Win3D_FindByType("NN_Error");
    }

    public static void NN_GeneralDialogs_ShowError(uint ids, bool online, Win3D? parent)
    {
        NN_GeneralDialogs_OpenError(ids, parent);

        int exitCode = 0;
        while (Win3D_FindByType("NN_Error") != null)
        {
            global::System.Threading.Thread.Sleep(10);
            if (!Main_PumpMessages(ref exitCode))
            {
                break;
            }
            if (online)
            {
                if (Globals.g_pServer != null)
                {
                    Globals.g_pServer.Update();
                }
            }
            else
            {
                WaitForClientRunPermission();
            }
            Win3D_Update(Timing_GetDelta());
            if (RenderMgr_BeginScene())
            {
                Win3D_Draw();
                RenderMgr_EndScene();
                RenderMgr_SwapBuffers();
            }
            if (!online)
            {
                GiveServerRunPermission();
            }
        }
    }

    public static bool NN_GeneralDialogs_ShowFatalError(string? message)
    {
        if (Win3D_FindByType("NN_Error") != null)
        {
            return true;
        }

        NN_Error? dialog = CreateError(null);
        if (dialog != null)
        {
            if (dialog.title != null)
            {
                dialog.title.show();
            }
            string text = Text.Fit(message!, 1024);
            if (dialog.text != null)
            {
                dialog.text.handle_message(TEXT_SET_TEXT, text, 0);
            }
            dialog.capture_mouse();
        }

        int exitCode = 0;
        global::System.Threading.Thread.Sleep(10);
        while (Main_PumpMessages(ref exitCode))
        {
            Win3D_Update(Timing_GetDelta());
            Win3D? window = Win3D_FindByType("NN_Error");
            if (window == null)
            {
                break;
            }
            if (RenderMgr_BeginScene())
            {
                Win3D_BeginDraw();
                window.draw();
                NeuroNet_FlushControls();
                Mouse_Update();
                RenderMgr_EndScene();
                RenderMgr_SwapBuffers();
            }
            global::System.Threading.Thread.Sleep(10);
        }
        return true;
    }

    public static bool NN_GeneralDialogs_PromptText(uint ids, ref string text, bool online, uint okTip)
    {
        PromptSetup setup = new() { firstTip = okTip, secondTip = 0, kind = PROMPT_TEXT };
        global::System.Runtime.CompilerServices.StrongBox<int> result = new(ANSWER_NO);
        global::System.Runtime.CompilerServices.StrongBox<string> value = new(text);
        NN_Prompt? prompt = OpenPrompt(setup);
        if (prompt != null)
        {
            prompt.set_text(ids, STYLE_PROMPT);
            if (prompt.edit != null)
            {
                prompt.edit.set_text(text, in global::System.Runtime.CompilerServices.Unsafe.NullRef<RGBA>());
            }
            prompt.value = value;
            prompt.result = result;
            prompt.capture_mouse();
        }

        bool waited = WaitForPrompt(online);
        text = value.Value!;
        if (!waited)
        {
            return false;
        }
        return result.Value == ANSWER_YES;
    }

    public static bool NN_GeneralDialogs_PromptYesNo(uint ids, uint style, bool online, int yesTip, int noTip)
    {
        PromptSetup setup = new() { firstTip = (uint)yesTip, secondTip = (uint)noTip, kind = PROMPT_YES_NO };
        global::System.Runtime.CompilerServices.StrongBox<int> result = new(ANSWER_NO);
        NN_Prompt? prompt = OpenPrompt(setup);
        if (prompt != null)
        {
            prompt.set_text(ids, style);
            prompt.result = result;
            prompt.capture_mouse();
        }

        if (!WaitForPrompt(online))
        {
            return false;
        }
        return result.Value == ANSWER_YES;
    }

    public static bool NN_GeneralDialogs_PromptChoice(RenderDisplayList? text, uint style, RenderDisplayList? choice1, RenderDisplayList? choice2, ref int choice, bool online)
    {
        PromptSetup setup = new() { firstTip = 0, secondTip = 0, kind = PROMPT_CHOICE };
        global::System.Runtime.CompilerServices.StrongBox<int> result = new(ANSWER_NO);
        NN_Prompt? prompt = OpenPrompt(setup);
        if (prompt != null)
        {
            prompt.set_text(text!, style);
            prompt.result = result;
            prompt.set_choice(0, choice1!);
            prompt.set_choice(1, choice2!);
            prompt.capture_mouse();
        }

        if (!WaitForPrompt(online))
        {
            return false;
        }

        if (result.Value == ANSWER_NO)
        {
            return false;
        }
        if (result.Value == ANSWER_FIRST)
        {
            choice = 0;
        }
        else if (result.Value == ANSWER_SECOND)
        {
            choice = 1;
        }
        return true;
    }

    public static void NN_GeneralDialogs_OpenBlocking()
    {
        if (Win3D_FindByType("BlockingDialog") != null)
        {
            return;
        }

        BlockingDialog? dialog = (BlockingDialog?)
            Win3D_CreateWindow("BlockingDialog", "BlockingDialog", null, 0);
        if (dialog != null)
        {
            PlaceDialog(dialog);
            dialog.capture_mouse();
        }
    }

    public static void NN_GeneralDialogs_CloseBlocking()
    {
        BlockingDialog? dialog = (BlockingDialog?)Win3D_FindByType("BlockingDialog");
        if (dialog != null)
        {
            if (Letterbox_IsOn())
            {
                dialog.mouseShown = false;
            }
            Pause_Resume(dialog.mouseShown);
            dialog.release_mouse();
            Win3D_Destroy(dialog);
        }
    }
}

internal static partial class NN_GeneralDialogs_cpp
{
    public const int PROMPT_TEXT = 0;
    public const int PROMPT_YES_NO = 1;
    public const int PROMPT_CHOICE = 2;
    public const int ANSWER_NO = 0;
    public const int ANSWER_YES = 1;
    public const int ANSWER_FIRST = 2;
    public const int ANSWER_SECOND = 3;
    internal const uint DIALOG_Z_ORDER = 110;
    internal const uint DIALOG_LAYER = 6;
    internal const uint IDS_NETWORK_OPERATION = 0x736;
    internal const uint IDS_OK_TIP = 0xD48;
    internal const uint STYLE_PROMPT = 0x5C12;
    internal const float PROMPT_TEXT_WIDTH = 0.7f;
    internal const float PROMPT_TEXT_HEIGHT = 0.15f;
    internal const float PROMPT_TEXT_X = -0.35f;
    internal const float PROMPT_TEXT_Y = 0.12f;
    internal const float PROMPT_EDIT_WIDTH = 0.6f;
    internal const float PROMPT_EDIT_HEIGHT = 0.03f;
    internal const float PROMPT_EDIT_X = -0.3f;
    internal const float PROMPT_EDIT_Y = -0.015f;

    public partial class PromptSetup
    {
        public uint firstTip;
        public uint secondTip;
        public int kind;
    }

    internal static readonly Vector ORIGIN = new(0.0f, 0.0f, 0.0f);

    internal static void MoveDialog(WinControl? dialog, MsgArg offset)
    {
        dialog!.set_offset((Vector)offset.Ref!);
        dialog.move_to(dialog.transform.Translation);
    }

    internal static void PlaceDialog(WinControl? dialog)
    {
        dialog!.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(ORIGIN), 0);
    }

    public partial class NN_NetworkOperation : WinControl, Event.Handler
    {
        public NN_NetworkOperation()
        {
            Timing_Pause();
            win3DModalCount++;
        }

        protected override void Destruct()
        {
            win3DModalCount--;
            Win3D_SetFocus(null);
            KeyMap_RemoveHandler(this);
            Timing_Unpause();
            Event.Handler.Destruct(this);
            base.Destruct();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            Mouse_SetCursor("Arrow", false);
            create_static("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", new Vector(0.0f, 0.0f, -1.0f),
                null, ORIGIN, false, false, false, true, true, false, true, 0, 0, false, ORIGIN);
            text = create_text("ExitText", "Normal", new Vector(0.0f, 0.059f, -1.0f), null, 0.36f, 0.03f, 1.25f,
                (int)IDS_NETWORK_OPERATION, 1, 0, false);
            text!.block!.set_wrap(true);
            zOrder = DIALOG_Z_ORDER;
            layer = DIALOG_LAYER;
            paused = Pause_Suspend();
            Win3D_SetFocus(this);
            KeyMap_PushHandler(this);
            ((Event.Handler)this).add(USER_CANCEL);
            ((Event.Handler)this).add(USER_ENTER);
            return base.setup(parent, param);
        }

        public override void draw()
        {
            NeuroNet_FlushControls();
            base.draw();
        }

        public override bool on_key(int key, in WinKey state)
        {
            if (!state.down && key == VK_ESCAPE)
            {
                close();
                return true;
            }
            return false;
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            if (message == WIN_VENDOR_SHOW_AT)
            {
                MoveDialog(this, arg1);
            }
            return 0;
        }

        public virtual bool handle(int @event)
        {
            switch (@event)
            {
                case USER_CANCEL:
                    close();
                    return true;
                case USER_ENTER:
                    return true;
            }
            return false;
        }

        public void close()
        {
            Pause_Resume(paused);
            release_mouse();
            Win3D_Destroy(this);
        }

        public bool paused;
        public TextControl? text;
    }

    public partial class BlockingDialog : WinControl
    {
        public BlockingDialog()
        {
            mouseShown = true;
            Timing_Pause();
            win3DModalCount++;
        }

        protected override void Destruct()
        {
            win3DModalCount--;
            Win3D_SetFocus(null);
            Timing_Unpause();
            base.Destruct();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            Mouse_SetCursor("Arrow", false);
            zOrder = 100;
            layer = DIALOG_LAYER;
            mouseShown = Pause_Suspend();
            Win3D_SetFocus(this);
            size = new WinSize(2.0f, 2.0f, 0.0f);
            return base.setup(parent, param);
        }

        public override void draw()
        {
            NeuroNet_FlushControls();
            base.draw();
        }

        public bool mouseShown;
    }

    public partial class NN_Error : WinControl, Event.Handler
    {
        public NN_Error()
        {
            Timing_Pause();
            win3DModalCount++;
        }

        protected override void Destruct()
        {
            win3DModalCount--;
            Win3D_SetFocus(null);
            KeyMap_RemoveHandler(this);
            Timing_Unpause();
            Event.Handler.Destruct(this);
            base.Destruct();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            Mouse_SetCursor("Arrow", false);
            create_static("Frame", "Interface\\NeuroNet\\errorexplanation.cmp", new Vector(0.0f, 0.0f, -1.7f), null,
                ORIGIN, false, false, false, true, true, false, true, 0, 0, false, ORIGIN);
            text = create_text("Text", "SubHeader", new Vector(0.0f, 0.0f, -1.0f), null, 0.53f, 0.1335f, 1.25f, 0, 1, 0,
                false);
            text!.block!.set_wrap(true);
            button = create_button("ErrorOkayButton", "ui_select_item", new Vector(-0.012f, -0.075f, -1.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, false, 0, 0, 0);
            okText = create_text("ErrorOkayText", "ButtonText", new Vector(-0.023f, -0.09f, -1.0f), null, 0.158f,
                0.06f, 1.25f, (int)IDS_OK, 1, 0, false);
            title = create_text("ErrorDialogTitle", "PageHeader", new Vector(-0.231f, 0.117f, -1.0f), null, 0.45f,
                0.06f, 1.2f, 1000, 1, 0, true);
            title!.block!.set_wrap(true);
            title.handle_message(TEXT_SET_TEXT, PRODUCT_ERROR_TITLE, 0);
            zOrder = DIALOG_Z_ORDER;
            layer = DIALOG_LAYER;
            paused = Pause_Suspend();
            Win3D_SetFocus(this);
            KeyMap_PushHandler(this);
            ((Event.Handler)this).add(USER_CANCEL);
            ((Event.Handler)this).add(USER_ENTER);
            return base.setup(parent, param);
        }

        public override void draw()
        {
            NeuroNet_FlushControls();
            base.draw();
        }

        public override bool on_key(int key, in WinKey state)
        {
            if (state.down && (key == VK_ESCAPE || key == VK_RETURN))
            {
                close();
                return true;
            }
            return false;
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            switch (message)
            {
                case WIN_CLICKED:
                    if (arg1 == MsgArg.Of(button))
                    {
                        close();
                    }
                    break;
                case WIN_VENDOR_SHOW_AT:
                    MoveDialog(this, arg1);
                    break;
            }
            return 0;
        }

        public virtual bool handle(int @event)
        {
            switch (@event)
            {
                case USER_CANCEL:
                case USER_ENTER:
                    close();
                    return true;
            }
            return false;
        }

        public void close()
        {
            if (parent != null)
            {
                parent.handle_command(CONFIRM_ANSWERED, 0, 0);
            }
            Pause_Resume(paused);
            release_mouse();
            Win3D_Destroy(this);
        }

        public bool paused;
        public TextControl? text;
        public WireButtonControl? button;
        public TextControl? okText;
        public TextControl? title;
    }

    public partial class NN_Prompt : WinControl, Event.Handler
    {
        public NN_Prompt()
        {
            win3DModalCount++;
        }

        protected override void Destruct()
        {
            win3DModalCount--;
            Win3D_SetFocus(null);
            Event.Handler.Destruct(this);
            base.Destruct();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            if (!base.setup(parent, 0))
            {
                return false;
            }

            PromptSetup prompt = param.AsObject<PromptSetup>()!;
            Mouse_SetCursor("Arrow", false);
            kind = prompt.kind;
            create_static("PromptFrame", "Interface\\NeuroNet\\errorexplanation.cmp", new Vector(0.0f, 0.0f, -1.7f),
                null, ORIGIN, false, false, false, true, true, false, true, 0, 0, false, ORIGIN);
            text = create_rich_text("PromptText", PROMPT_TEXT_WIDTH, PROMPT_TEXT_HEIGHT,
                new Vector(PROMPT_TEXT_X, PROMPT_TEXT_Y, -1.0f), true);

            if (kind == PROMPT_TEXT)
            {
                edit = (RichTextEditWin?)Win3D_CreateWindow("PromptEdit", "RichTextEditWin", this, 0);
            }
            if (edit != null)
            {
                edit.set_size(PROMPT_EDIT_WIDTH, PROMPT_EDIT_HEIGHT);
                edit.set_position(new Vector(PROMPT_EDIT_X, PROMPT_EDIT_Y, -1.0f));
                edit.set_outline(false);
                edit.set_password(true);
                edit.set_use_style(true);
                edit.set_ime(false);
                edit.get_style().nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
                RenderDisplayList prefix = edit.get_prefix();
                prefix.nodes.clear();
                prefix.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                prefix.nodes.push_back(new RDLNodePtr(new TextPtrNode(" ", -1)));
                edit.rebuild();
                edit.focus();
            }

            uint firstTip = kind == PROMPT_TEXT ? IDS_OK_TIP : 0;
            if (prompt.firstTip != 0)
            {
                firstTip = prompt.firstTip;
            }
            uint secondTip = prompt.secondTip;

            Vector buttonSize = new Vector(0.05f, 0.017f, 0.0f);
            if (kind == PROMPT_TEXT)
            {
                first = create_rich_text_button("PromptOk", "ui_select_item", new Vector(0.0f, -0.065f, -1.0f), buttonSize,
                    false, false, (int)firstTip, IDS_OK, 0, 0);
            }
            else if (kind == PROMPT_YES_NO || kind == PROMPT_CHOICE)
            {
                bool yesNo = kind == PROMPT_YES_NO;
                first = create_rich_text_button("PromptYes", "ui_select_item", new Vector(-0.07f, -0.065f, -1.0f),
                    buttonSize, false, false, (int)firstTip, yesNo ? IDS_YES : 0, 0, 0);
                second = create_rich_text_button("PromptNo", "ui_select_item", new Vector(0.07f, -0.065f, -1.0f),
                    buttonSize, false, false, (int)secondTip, yesNo ? IDS_NO : 0, 0, 0);
            }

            cancel = create_button_control("PromptExit", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.345f, 0.105f, -1.0f), null, new Vector(0.02f, 0.02f, 0.0f), false,
                false, false, false, 0, 0, 0);
            zOrder = DIALOG_Z_ORDER;
            layer = DIALOG_LAYER;
            switch (kind)
            {
                case PROMPT_YES_NO:
                    ((Event.Handler)this).add(USER_YES);
                    ((Event.Handler)this).add(USER_NO);
                    ((Event.Handler)this).add(USER_CANCEL);
                    break;
                case PROMPT_CHOICE:
                    ((Event.Handler)this).add(USER_CANCEL);
                    break;
            }
            Win3D_SetFocus(this);
            return true;
        }

        public override void draw()
        {
            NeuroNet_FlushControls();
            base.draw();
        }

        public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
        {
            switch (command)
            {
                case RICHTEXTEDIT_ENTER:
                    close(ANSWER_YES);
                    return true;
                case RICHTEXTEDIT_CANCEL:
                    close(ANSWER_NO);
                    return true;
            }
            return base.handle_command(command, arg1, arg2);
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            switch (message)
            {
                case WIN_CLICKED:
                    if (arg1 == MsgArg.Of(cancel))
                    {
                        close(ANSWER_NO);
                    }
                    else if (arg1 == MsgArg.Of(second))
                    {
                        close(kind == PROMPT_CHOICE ? ANSWER_SECOND : ANSWER_NO);
                    }
                    else if (arg1 == MsgArg.Of(first))
                    {
                        close(kind == PROMPT_CHOICE ? ANSWER_FIRST : ANSWER_YES);
                    }
                    break;
                case WIN_VENDOR_SHOW_AT:
                    MoveDialog(this, arg1);
                    break;
            }
            return 0;
        }

        public virtual bool handle(int @event)
        {
            switch (@event)
            {
                case USER_YES:
                    close(ANSWER_YES);
                    return true;
                case USER_CANCEL:
                case USER_NO:
                    close(ANSWER_NO);
                    return true;
            }
            return false;
        }

        public void set_text(uint ids, uint style)
        {
            if (text != null && ids != 0)
            {
                RenderDisplayList list = new();
                list.nodes.push_back(new RDLNodePtr(new StyleNode((ushort)style)));
                if (RichText_ReadInfocard(ids, list))
                {
                    text.clear();
                    text.append(list);
                }
                list.Delete();
            }
        }

        public void set_text(RenderDisplayList list, uint style)
        {
            if (text != null)
            {
                text.clear();
                text.append(new StyleNode((ushort)style));
                text.append(list);
            }
        }

        public void set_choice(int which, RenderDisplayList list)
        {
            RichTextWireButtonControl? button = which == 0 ? first : which == 1 ? second : null;
            if (button == null)
            {
                return;
            }
            RichTextWin? buttonText = button.richTextRef;
            buttonText!.clear();
            buttonText.append(new StyleNode(RICHTEXT_BUTTON_STYLE));
            buttonText.append(new JustifyNode(JUSTIFY_CENTER));
            buttonText.append(list);
        }

        public void close(int answer)
        {
            if (edit != null && value != null)
            {
                string buffer = "";
                edit.get_text(ref buffer, 1024);
                value.Value = buffer;
            }
            if (result != null)
            {
                result.Value = answer;
            }
            release_mouse();
            Win3D_Destroy(this);
        }

        public global::System.Runtime.CompilerServices.StrongBox<int>? result = null;
        public global::System.Runtime.CompilerServices.StrongBox<string>? value = null;
        public int kind = PROMPT_TEXT;
        public RichTextWin? text;
        public RichTextEditWin? edit;
        public ButtonControl? cancel;
        public RichTextWireButtonControl? second;
        public RichTextWireButtonControl? first;
    }

    internal static WINFACTORY<NN_NetworkOperation> networkOperationFactory;
    internal static WINFACTORY<BlockingDialog> blockingDialogFactory;
    internal static WINFACTORY<NN_Error> errorFactory;
    internal static WINFACTORY<NN_Prompt> promptFactory;

    internal static NN_Error? CreateError(Win3D? parent)
    {
        NN_Error? dialog = (NN_Error?)Win3D_CreateWindow("NN_Error", "NN_Error", parent, 0);
        if (dialog != null)
        {
            PlaceDialog(dialog);
        }
        return dialog;
    }

    internal static NN_Prompt? OpenPrompt(PromptSetup setup)
    {
        Win3D? window = Win3D_FindByType("NN_Prompt");
        if (window == null)
        {
            window = Win3D_CreateWindow("NN_Prompt", "NN_Prompt", null, MsgArg.Of(setup));
        }
        NN_Prompt? prompt = (NN_Prompt?)window;
        if (prompt != null)
        {
            PlaceDialog(prompt);
        }
        return prompt;
    }

    internal static bool WaitForPrompt(bool online)
    {
        int exitCode = 0;
        while (Win3D_FindByType("NN_Prompt") != null)
        {
            global::System.Threading.Thread.Sleep(10);
            UpdateGameTime();
            if (!Main_PumpMessages(ref exitCode))
            {
                return false;
            }
            if (online)
            {
                if (Globals.g_pServer != null)
                {
                    Globals.g_pServer.Update();
                }
            }
            else
            {
                WaitForClientRunPermission();
            }
            double dt = Timing_GetDelta();
            Win3D_Update(dt);
            if (currentEnvironment != null)
            {
                currentEnvironment.update((float)dt);
            }
            if (!online)
            {
                GiveServerRunPermission();
            }
        }
        return true;
    }
}
