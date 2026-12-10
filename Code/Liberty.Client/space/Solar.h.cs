
namespace Liberty.Client;

public partial class Solar : EquippedObj
{
    public StarEffects.Star? star;
    public bool ringActive;
    public ID_String jumpEffect = new();
    public JumpGateEffect? jumpGateEffect;
}
