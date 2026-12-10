
namespace Liberty.Client;

public partial class NN_OfferDialog : WinControl, Event.Handler
{
    public global::System.Action<object?, int>? callback;
    public object? user;
    public bool acceptOnly;
    public WireButtonControl? acceptButton;
    public TextControl? acceptText;
    public ButtonControl? closeButton;
    public TextControl? title;
    public RichTextWin? body;
    public uint unknown350;
    public WireButtonControl? declineButton;
    public TextControl? declineText;
    public WireButtonControl? close2Button;
    public TextControl? closeText;
}
