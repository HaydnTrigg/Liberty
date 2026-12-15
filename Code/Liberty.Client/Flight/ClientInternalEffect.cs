using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientInternalEffect : ClientEquip
{
    public Sound.Source? Sound;

    public ClientInternalEffect(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        Sound = null;

        if (!RequiredClientArchetype.UseSound.IsEmpty())
        {
            ArchetypeClient.SoundArchetype? useSound = ArchetypeClient.IniSound.Find(RequiredClientArchetype.UseSound);
            if (useSound != null)
            {
                Sound = new Sound.Source3D();
                Sound.SetLoop(true);
                Sound.Attach(owner.GetIndex(), Transform.Identity);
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

    public override void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification && Sound != null)
        {
            Sound.Stop();
        }

        base.Notify(notification);
    }

    public ArchetypeClient.InternalEffect RequiredClientArchetype => RequiredEquipment.GetArchetype().RequireClientObject<ArchetypeClient.InternalEffect>();
}
