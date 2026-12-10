
namespace Liberty.Client;
using static Liberty.Client.NN_OfferDialog_cpp;

public partial class NN_OfferDialog
{
    public NN_OfferDialog()
    {
        neuroNetDialogOpen = true;
        acceptOnly = false;
    }

    protected override void Destruct()
    {
        neuroNetDialogOpen = false;
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public override bool setup(Win3D? owner, MsgArg param)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        create_static("OfferDialogBackground", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", zero, null, zero,
            false, false, false, true, false, false, true, 0, 0, false, zero);
        title = create_text("OfferDialogTitle", "PageHeader", new Vector(-0.418f, 0.253f, 0.0f), null, 0.839f, 0.06f, 1.2f,
            0x3E8, 1, 0, true);
        body = create_rich_text("OfferDialogOfferText", 0.785f, 0.34f, new Vector(-0.4f, 0.181f, 0.0f), true);
        acceptButton = create_button("OfferDialogAcceptButton", "ui_select_item", new Vector(-0.142f, -0.21f, 0.0f),
            new Vector(0.09f, 0.026f, 0.0f), false, false, 0x332, 0, 0);
        closeButton = create_button_control("OfferDialogCloseButton", "Interface\\TextOffer\\x.3db", null,
            "ui_select_item", null, new Vector(0.397f, 0.231f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false,
            false, false, (int)IDS_CLOSE, 0, 0);
        declineButton = create_button("OfferDialogDeclineButton", "ui_select_item", new Vector(0.13f, -0.21f, 0.0f),
            new Vector(0.09f, 0.026f, 0.0f), false, false, 0x333, 0, 0);
        acceptText = create_text("OfferDialogAcceptText", "ButtonText", new Vector(-0.23f, -0.188f, 0.0f), null, 0.172f,
            0.06f, 1.5f, 0x4AD, 1, 0, true);
        declineText = create_text("OfferDialogDeclineText", "ButtonText", new Vector(0.041f, -0.188f, 0.0f), null, 0.177f,
            0.06f, 1.5f, 0x548, 1, 0, true);
        close2Button = create_button("OfferDialogClose2Button", "ui_select_item", new Vector(0.0f, -0.21f, 0.0f),
            new Vector(0.09f, 0.026f, 0.0f), false, false, 0x334, 0, 0);
        closeText = create_text("OfferDialogCloseText", "ButtonText", new Vector(-0.09f, -0.19f, 0.0f), null, 0.179f, 0.06f,
            1.5f, 0x3A1, 1, 0, true);
        move_to(new Vector(0.0f, 0.0f, -1.288f));
        ((Event.Handler)this).add(USER_CANCEL);
        return base.setup(owner, param);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_CLICKED)
        {
            if (arg1 == MsgArg.Of(closeButton) ||
                arg1 == MsgArg.Of(declineButton) ||
                arg1 == MsgArg.Of(close2Button))
            {
                if (callback != null)
                {
                    callback(user, OFFER_DECLINED);
                }
                return 1;
            }
            if (arg1 == MsgArg.Of(acceptButton))
            {
                if (callback != null)
                {
                    callback(user, OFFER_ACCEPTED);
                }
                return 1;
            }
        }
        return 0;
    }

    public virtual bool handle(int @event)
    {
        if (@event == USER_CANCEL && !acceptOnly)
        {
            if (callback != null)
            {
                callback(user, OFFER_DECLINED);
            }
            return true;
        }
        return false;
    }

    private static uint[] open_TITLES = { 0x546, 0x650, 0x547, 0x651, 0x651 };

    public void open(int mode, FmtStr text, bool accept_only, global::System.Action<object?, int>? callback, object? user)
    {
        if (mode != 1)
        {
            KnowledgeMap_LearnText(text);
        }
        this.callback = callback;
        this.user = user;

        string formatted = "";
        text.sprintf(ref formatted, neuroNetBufferSize);
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, formatted);
        string chars = NeuroNet_Text()!;
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        RichText_Read(chars, (uint)chars.Length, list, false);
        body!.set_scroll(0, 0);
        body.clear();
        body.append(list);

        title!.handle_message(TEXT_SET_IDS, open_TITLES[mode], 0);

        if (mode == 0 || mode == 3 || mode == 1)
        {
            close2Button!.hide();
            closeText!.hide();
            acceptButton!.show();
            acceptText!.show();
            declineButton!.show();
            declineText!.show();
        }
        else if (mode == 2 || mode == 4)
        {
            acceptButton!.hide();
            acceptText!.hide();
            declineButton!.hide();
            declineText!.hide();
            close2Button!.show();
            closeText!.show();
        }

        if (accept_only)
        {
            declineButton!.hide();
            declineText!.hide();
            closeButton!.hide();
            acceptOnly = true;

            var offsetBox = new global::System.Runtime.CompilerServices.StrongBox<Vector>();
            acceptButton!.handle_message(WIN_GET_OFFSET, MsgArg.Of(offsetBox), 0);
            Vector offset = offsetBox.Value;
            Vector middle = new Vector(0.0f, -0.21f, 0.0f);
            acceptButton.handle_message(WIN_SET_OFFSET, MsgArg.Of(middle), 0);
            Vector moved = middle - offset;

            var textOffsetBox = new global::System.Runtime.CompilerServices.StrongBox<Vector>();
            acceptText!.handle_message(WIN_GET_OFFSET, MsgArg.Of(textOffsetBox), 0);
            Vector textOffset = textOffsetBox.Value;
            textOffset += moved;
            acceptText.handle_message(WIN_SET_OFFSET, MsgArg.Of(textOffset), 0);
        }
        list.Delete();
    }
}

internal static partial class NN_OfferDialog_cpp
{
    internal static WINFACTORY<NN_OfferDialog> factory;
    internal const int OFFER_ACCEPTED = 0;
    internal const int OFFER_DECLINED = 1;
}
