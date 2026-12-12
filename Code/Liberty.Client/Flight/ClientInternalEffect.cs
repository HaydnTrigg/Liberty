using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class ClientInternalEffect : ClientEquip
{
    public ArchetypeClient.InternalEffect? ClientArchetype()
    {
        return Equipment != null ? (ArchetypeClient.InternalEffect?)Equipment.GetArchetype()!.ClientObject : null;
    }

    public Sound.Source? Sound;

    public ClientInternalEffect(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        Sound = null;

        if (!ClientArchetype()!.UseSound.IsEmpty())
        {
            ArchetypeClient.SoundArchetype? useSound = ArchetypeClient.IniSound.Find(ClientArchetype()!.UseSound);
            if (useSound != null)
            {
                Sound = new Sound.Source3D();
                Sound.SetLoop(true);
                Sound.Attach(owner!.GetIndex(), Transform.Identity);
                Sound.PlayFrom(useSound, 0);
            }
        }
    }

    protected override void Destruct()
    {
        if (Sound != null)
        {
            Sound.Stop();
            Sound.Release();
            Sound = null;
        }
        base.Destruct();
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting && Sound != null)
        {
            Sound.Stop();
        }

        base.Notify(@event, data);
    }
}
