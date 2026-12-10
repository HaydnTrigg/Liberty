
namespace Liberty.Client;

public partial class CliRunningLight : ClientEquip
{
    public Archetype_Client.CliEQLight? cliarch()
    {
        return equip != null ? (Archetype_Client.CliEQLight?)equip.EquipArch()!.cliObj : null;
    }

    public EffectInstance light = new();

    protected override void Destruct()
    {
        light.Delete();
        base.Destruct();
    }
}

public partial class CliCloakingDevice : ClientEquip
{
}

public partial class CliAttachedFX : ClientEquip
{
    public Archetype_Client.CliEQAttachedFX? cliarch()
    {
        return equip != null ? (Archetype_Client.CliEQAttachedFX?)equip.EquipArch()!.cliObj : null;
    }

    public EffectInstance effect = new();

    protected override void Destruct()
    {
        effect.Delete();
        base.Destruct();
    }
}

public partial class CliInternalFX : ClientEquip
{
    public Archetype_Client.CliEQInternalFX? cliarch()
    {
        return equip != null ? (Archetype_Client.CliEQInternalFX?)equip.EquipArch()!.cliObj : null;
    }

    public Sound.Source? sound;
}

public partial class CliRepairDroid : ClientEquip
{
    public Archetype_Client.CliEQRepairDroid? cliarch()
    {
        return equip != null ? (Archetype_Client.CliEQRepairDroid?)equip.EquipArch()!.cliObj : null;
    }

    public EffectInstance effect = new();
}
