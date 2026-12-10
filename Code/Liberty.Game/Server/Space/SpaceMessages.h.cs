
namespace Liberty.Game.Server;

public partial class DamageMessage : IClone<DamageMessage>
{
    public DamageMessage()
    {
        @object = 0;
        system = 0;
        inflictor = 0;
        equipType = 0;
        groupType = 0;
        cause = 0;
        damage = 0.0f;
        relativeDamage = 0.0f;
        relativeHealth = 0.0f;
    }

    public uint @object;
    public uint system;
    public uint inflictor;
    public uint equipType;
    public uint groupType;
    public uint cause;
    public float damage;
    public float relativeDamage;
    public float relativeHealth;

    public DamageMessage Clone()
    {
        DamageMessage copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DamageMessage other)
    {
        @object = other.@object;
        system = other.system;
        inflictor = other.inflictor;
        equipType = other.equipType;
        groupType = other.groupType;
        cause = other.cause;
        damage = other.damage;
        relativeDamage = other.relativeDamage;
        relativeHealth = other.relativeHealth;
    }
}

public partial class DamageNotice
{
    public uint system;
    public uint inflictor;
    public uint @object;
    public uint equipType;
    public uint groupType;
    public uint cause;
    public float damage;
    public float relativeDamage;
    public float relativeHealth;
}

public partial class EquipLootMessage
{
    public uint system;
    public uint inflictor;
    public uint @object;
    public uint cause;
    public EquipDesc item = new();
}

public partial class ObjectDestroyedMessage
{
    public ObjectDestroyedMessage()
    {
        @object = 0;
        killer = 0;
        system = 0;
        ownerPlayer = 0;
        type = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public uint @object;
    public uint killer;
    public uint system;
    public uint ownerPlayer;
    public uint type;
    public Vector position;
    public EquipDescVector loot = new();

    protected virtual void Destruct()
    {
        loot.Delete();
    }

    public void Delete() => Destruct();
}

public partial class ShipJumpedMessage
{
    public uint ship;
    public uint gate;
    public uint system;
}

public partial class SystemExitMessage
{
    public uint system;
    public uint toSystem;
    public uint client;
}

public partial class SystemEnterMessage
{
    public SystemEnterMessage()
    {
        system = 0;
        fromSystem = 0;
        client = 0;
        gate = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public uint system;
    public uint fromSystem;
    public uint client;
    public uint gate;
    public Vector position;
}
