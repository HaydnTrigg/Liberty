
namespace Liberty.Client;

public partial class CliShield : ClientEquip
{
    public Archetype_Client.CliEQShieldGenerator? cliarch()
    {
        if (equip == null)
        {
            return null;
        }
        Archetype.ShieldGenerator? generator = ((CEShield)equip).ShieldGenArch();
        return generator != null ? (Archetype_Client.CliEQShieldGenerator?)generator.cliObj : null;
    }

    public Archetype_Client.ISound? collapseSound;
    public Archetype_Client.ISound? rebuiltSound;
}

public partial class CliShieldGenerator : ClientEquip
{
}
