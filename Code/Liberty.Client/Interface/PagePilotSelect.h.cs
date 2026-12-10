
namespace Liberty.Client;

public partial class NewCharacter
{
    public SCreateCharacterInfo info;
    public int faction;
}

public partial class PagePilotSelect : UIPage.MasterWin
{
    public UIPage.PageLoader loader = new();
    public int nextState;
    public NewCharacter character;
    public ref SCreateCharacterInfo info => ref character.info;
    public ref int faction => ref character.faction;
    public RenderDisplayList backText = new();
    public RenderDisplayList selectText = new();
    public double time;
    public bool closing;
    public int choice;
    public Vector unknownE8;
    public Vector framePosition;
    public UIPage.WinPtr<Win3D> dataFrame = new();
    public UIPage.WinPtr<UIWinDeform> baseCostume = new();
    public UIPage.WinPtr<UITextMsgButton> back = new();
    public UIPage.WinPtr<UITextMsgButton> selectShip = new();
    public UIPage.WinPtr<UITextEdit> characterName = new();
    public UIPage.WinPtr<UIRichTextWin> startingDesc = new();
    public UIPage.WinPtr<UIRichTextWin> title = new();
    public UIPage.WinPtr<UIRichTextWin> nameLabel = new();
    public RenderDisplayList unknown120 = new();
    public RenderDisplayList nameLabelText = new();
    public RenderDisplayList baseHeading = new();
    public RenderDisplayList shipHeading = new();
    public RenderDisplayList loadoutHeading = new();
    public RenderDisplayList moneyHeading = new();
    public RenderDisplayList packageText = new();
    public RenderDisplayList titleText = new();
}
