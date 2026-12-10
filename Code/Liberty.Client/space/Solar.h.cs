
namespace Liberty.Client;

public partial class Solar : EquippedObj
{
    public StarEffects.Star? star;
    public string dockScript { get; set => field = Text.Fit(value, 259); } = "";
    public bool ringActive;
    public Vector burnColor;
    public ID_String jumpEffect = new();
    public JumpGateEffect? jumpGateEffect;
}
