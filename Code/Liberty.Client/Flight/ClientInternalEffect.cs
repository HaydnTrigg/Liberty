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
            if (ArchetypeClient.IniSound.Find(RequiredClientArchetype.UseSound) is { } useSound)
            {
                Sound = new Sound.Source3D();
                Sound.SetLoop(true);
                Sound.Attach(owner.GetInstance(), Transform.Identity);
                Sound.PlayFrom(useSound, 0);
            }
        }
    }

    public override void Delete()
    {
        if (Sound != null)
        {
            Sound.Stop();
            Sound.Release();
            Sound = null;
        }
        base.Delete();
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
