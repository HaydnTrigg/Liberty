using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetOfferDialog : WindowControl, Event.IHandler
{
    public global::System.Action<object?, int>? Callback;

    public object? CallbackState;

    public bool AcceptOnly;

    public WireButtonControl? AcceptButton;

    public TextControl? AcceptText;

    public ButtonControl? CloseButton;

    public TextControl? Title;

    public RichTextWindow? OfferText;

    public WireButtonControl? DeclineButton;

    public TextControl? DeclineText;

    public WireButtonControl? BottomCloseButton;

    public TextControl? BottomCloseText;

    public NeuroNetOfferDialog()
    {
        WindowManager.NeuroNetDialogOpen = true;
        AcceptOnly = false;
    }

    protected override void Destruct()
    {
        WindowManager.NeuroNetDialogOpen = false;
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? owner, object? argument)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        CreateStatic("OfferDialogBackground", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", zero, null, zero,
            false, false, false, true, false, false, 0);
        Title = CreateText("OfferDialogTitle", "PageHeader", new Vector(-0.418f, 0.253f, 0.0f), null, 0.839f, 0.06f, 0x3E8, 1, 0, true);
        OfferText = CreateRichText("OfferDialogOfferText", 0.785f, 0.34f, new Vector(-0.4f, 0.181f, 0.0f), true);
        AcceptButton = CreateButton("OfferDialogAcceptButton", "ui_select_item", new Vector(-0.142f, -0.21f, 0.0f),
            new Vector(0.09f, 0.026f, 0.0f), false, 0x332, 0, 0);
        CloseButton = CreateButtonControl("OfferDialogCloseButton", "Interface\\TextOffer\\x.3db", null,
            "ui_select_item", null, new Vector(0.397f, 0.231f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false, (int)ResourceStrings.IdsClose, 0, 0);
        DeclineButton = CreateButton("OfferDialogDeclineButton", "ui_select_item", new Vector(0.13f, -0.21f, 0.0f),
            new Vector(0.09f, 0.026f, 0.0f), false, 0x333, 0, 0);
        AcceptText = CreateText("OfferDialogAcceptText", "ButtonText", new Vector(-0.23f, -0.188f, 0.0f), null, 0.172f,
            0.06f, 0x4AD, 1, 0, true);
        DeclineText = CreateText("OfferDialogDeclineText", "ButtonText", new Vector(0.041f, -0.188f, 0.0f), null, 0.177f,
            0.06f, 0x548, 1, 0, true);
        BottomCloseButton = CreateButton("OfferDialogClose2Button", "ui_select_item", new Vector(0.0f, -0.21f, 0.0f),
            new Vector(0.09f, 0.026f, 0.0f), false, 0x334, 0, 0);
        BottomCloseText = CreateText("OfferDialogCloseText", "ButtonText", new Vector(-0.09f, -0.19f, 0.0f), null, 0.179f, 0.06f,
            0x3A1, 1, 0, true);
        MoveTo(new Vector(0.0f, 0.0f, -1.288f));
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        return base.Setup(owner, argument);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked)
        {
            if (sender == CloseButton ||
                sender == DeclineButton ||
                sender == BottomCloseButton)
            {
                if (Callback != null)
                {
                    Callback(CallbackState, OfferDeclined);
                }
                return true;
            }
            if (sender == AcceptButton)
            {
                if (Callback != null)
                {
                    Callback(CallbackState, OfferAccepted);
                }
                return true;
            }
        }
        return false;
    }

    public virtual bool Handle(int @event)
    {
        if (@event == UserCommand.Cancel && !AcceptOnly)
        {
            if (Callback != null)
            {
                Callback(CallbackState, OfferDeclined);
            }
            return true;
        }
        return false;
    }

    private static uint[] s_titlesByMode = { 0x546, 0x650, 0x547, 0x651, 0x651 };

    public void Open(int mode, FormattedText text, bool acceptOnly, global::System.Action<object?, int>? callback, object? callbackState)
    {
        if (mode != 1)
        {
            KnowledgeMap.LearnText(text);
        }
        this.Callback = callback;
        this.CallbackState = callbackState;

        string formatted = "";
        text.Format(ref formatted, NeuroNet.BufferSize);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, formatted);
        string chars = NeuroNet.Text()!;
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        RichText.Read(chars, (uint)chars.Length, list, false);
        OfferText!.SetScroll(0, 0);
        OfferText.Clear();
        OfferText.Append(list);

        Title!.ReplaceTextIds(s_titlesByMode[mode]);

        if (mode == 0 || mode == 3 || mode == 1)
        {
            BottomCloseButton!.Hide();
            BottomCloseText!.Hide();
            AcceptButton!.Show();
            AcceptText!.Show();
            DeclineButton!.Show();
            DeclineText!.Show();
        }
        else if (mode == 2 || mode == 4)
        {
            AcceptButton!.Hide();
            AcceptText!.Hide();
            DeclineButton!.Hide();
            DeclineText!.Hide();
            BottomCloseButton!.Show();
            BottomCloseText!.Show();
        }

        if (acceptOnly)
        {
            DeclineButton!.Hide();
            DeclineText!.Hide();
            CloseButton!.Hide();
            AcceptOnly = true;

            Vector offset = AcceptButton!.Offset;
            Vector middle = new Vector(0.0f, -0.21f, 0.0f);
            AcceptButton.SetModelOffset(middle);
            Vector moved = middle - offset;

            Vector textOffset = AcceptText!.Offset;
            textOffset += moved;
            AcceptText.SetModelOffset(textOffset);
        }
        list.Delete();
    }

    internal const int OfferAccepted = 0;

    internal const int OfferDeclined = 1;
}
