
namespace Liberty.Client;

public partial class CliTractor : ClientEquip
{
    public CETractor? tractor()
    {
        return (CETractor?)equip;
    }

    public Archetype_Client.CliEQTractor? cliarch()
    {
        return equip != null ? (Archetype_Client.CliEQTractor?)equip.EquipArch()!.cliObj : null;
    }

    public EffectInstance beam = new();
    public EffectInstance operating = new();
    public EffectArch? operatingEffect;
    public Archetype_Client.ISound? completeSound;
}
