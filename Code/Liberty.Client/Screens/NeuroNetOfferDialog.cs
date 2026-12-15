using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class NeuroNetOfferDialog : WindowControl, Event.IHandler
{
    public global::System.Action<OfferAnswer>? Callback;

    public bool AcceptOnly;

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

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The offer dialog has no controls."); set; }

    public override bool Setup(Window3D? owner, IWindowSetup? setup)
    {
        Controls = new ControlSet(this);
        MoveTo(new Vector(0.0f, 0.0f, -1.288f));
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        return base.Setup(owner, setup);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked)
        {
            if (sender == Controls.CloseButton ||
                sender == Controls.DeclineButton ||
                sender == Controls.BottomCloseButton)
            {
                if (Callback != null)
                {
                    Callback(OfferAnswer.Declined);
                }
                return true;
            }
            if (sender == Controls.AcceptButton)
            {
                if (Callback != null)
                {
                    Callback(OfferAnswer.Accepted);
                }
                return true;
            }
        }
        return false;
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.Cancel && !AcceptOnly)
        {
            if (Callback != null)
            {
                Callback(OfferAnswer.Declined);
            }
            return true;
        }
        return false;
    }

    private static StringId[] s_titlesByMode = [(StringId)0x546, (StringId)0x650, (StringId)0x547, (StringId)0x651, (StringId)0x651];

    public void Open(OfferDialogMode mode, FormattedText text, bool acceptOnly, global::System.Action<OfferAnswer>? callback)
    {
        if (mode != OfferDialogMode.Bribe)
        {
            KnowledgeMap.LearnText(text);
        }
        this.Callback = callback;

        string formatted = "";
        text.Format(ref formatted, NeuroNet.BufferSize);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, formatted);
        string chars = NeuroNet.Text();
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.Read(chars, (uint)chars.Length, list, false);
        Controls.OfferText.SetScroll(0, 0);
        Controls.OfferText.Clear();
        Controls.OfferText.Append(list);

        Controls.Title.ReplaceTextIds(s_titlesByMode[(int)mode]);

        if (mode == OfferDialogMode.Mission || mode == OfferDialogMode.InformationOffer || mode == OfferDialogMode.Bribe)
        {
            Controls.BottomCloseButton.Hide();
            Controls.BottomCloseText.Hide();
            Controls.AcceptButton.Show();
            Controls.AcceptText.Show();
            Controls.DeclineButton.Show();
            Controls.DeclineText.Show();
        }
        else if (mode == OfferDialogMode.Rumor || mode == OfferDialogMode.Information)
        {
            Controls.AcceptButton.Hide();
            Controls.AcceptText.Hide();
            Controls.DeclineButton.Hide();
            Controls.DeclineText.Hide();
            Controls.BottomCloseButton.Show();
            Controls.BottomCloseText.Show();
        }

        if (acceptOnly)
        {
            Controls.DeclineButton.Hide();
            Controls.DeclineText.Hide();
            Controls.CloseButton.Hide();
            AcceptOnly = true;

            Vector offset = Controls.AcceptButton.Offset;
            Vector middle = new Vector(0.0f, -0.21f, 0.0f);
            Controls.AcceptButton.SetModelOffset(middle);
            Vector moved = middle - offset;

            Vector textOffset = Controls.AcceptText.Offset;
            textOffset += moved;
            Controls.AcceptText.SetModelOffset(textOffset);
        }
        list.Delete();
    }

    internal const StringId IdsDialogTitle = (StringId)0x3E8;
    internal const StringId IdsAcceptTip = (StringId)0x332;
    internal const StringId IdsDeclineTip = (StringId)0x333;
    internal const StringId IdsCloseTip = (StringId)0x334;
    internal const StringId IdsDecline = (StringId)0x548;

    private sealed class ControlSet
    {
        public readonly WireButtonControl AcceptButton;
        public readonly TextControl AcceptText;
        public readonly ButtonControl CloseButton;
        public readonly TextControl Title;
        public readonly RichTextWindow OfferText;
        public readonly WireButtonControl DeclineButton;
        public readonly TextControl DeclineText;
        public readonly WireButtonControl BottomCloseButton;
        public readonly TextControl BottomCloseText;

        public ControlSet(NeuroNetOfferDialog window)
        {
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            window.CreateStatic("OfferDialogBackground", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", zero, null, zero,
                false, false, false, true, false, false, 0);
            Title = window.CreateText("OfferDialogTitle", "PageHeader", new Vector(-0.418f, 0.253f, 0.0f), null, 0.839f, 0.06f, IdsDialogTitle, TextAlignment.Center, StringId.None, true);
            OfferText = window.CreateRichText("OfferDialogOfferText", 0.785f, 0.34f, new Vector(-0.4f, 0.181f, 0.0f), true);
            AcceptButton = window.CreateButton("OfferDialogAcceptButton", "ui_select_item", new Vector(-0.142f, -0.21f, 0.0f),
                new Vector(0.09f, 0.026f, 0.0f), false, IdsAcceptTip, UserCommand.None);
            CloseButton = window.CreateButtonControl("OfferDialogCloseButton", "Interface\\TextOffer\\x.3db", null,
                "ui_select_item", null, new Vector(0.397f, 0.231f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
            DeclineButton = window.CreateButton("OfferDialogDeclineButton", "ui_select_item", new Vector(0.13f, -0.21f, 0.0f),
                new Vector(0.09f, 0.026f, 0.0f), false, IdsDeclineTip, UserCommand.None);
            AcceptText = window.CreateText("OfferDialogAcceptText", "ButtonText", new Vector(-0.23f, -0.188f, 0.0f), null, 0.172f,
                0.06f, ResourceStrings.IdsAcceptButton, TextAlignment.Center, StringId.None, true);
            DeclineText = window.CreateText("OfferDialogDeclineText", "ButtonText", new Vector(0.041f, -0.188f, 0.0f), null, 0.177f,
                0.06f, IdsDecline, TextAlignment.Center, StringId.None, true);
            BottomCloseButton = window.CreateButton("OfferDialogClose2Button", "ui_select_item", new Vector(0.0f, -0.21f, 0.0f),
                new Vector(0.09f, 0.026f, 0.0f), false, IdsCloseTip, UserCommand.None);
            BottomCloseText = window.CreateText("OfferDialogCloseText", "ButtonText", new Vector(-0.09f, -0.19f, 0.0f), null, 0.179f, 0.06f,
                ResourceStrings.IdsCloseButton, TextAlignment.Center, StringId.None, true);
        }
    }
}
