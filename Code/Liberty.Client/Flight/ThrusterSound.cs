using System;
using Liberty.Audio;
using Liberty.Client.Audio;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ThrusterSound : Sound.Source
{
    public ArchetypeClient.SoundArchetype? CurrentSound()
    {
        if (Exterior)
        {
            return ExteriorSound != null ? ExteriorSound : InteriorSound;
        }
        return InteriorSound != null ? InteriorSound : ExteriorSound;
    }

    public void SetExterior(bool exterior)
    {
        if (Exterior != exterior)
        {
            if (!Exterior)
            {
                Exterior = true;
            }
            else
            {
                Exterior = false;
                if (InteriorSound == null)
                {
                    InteriorSound = ArchetypeClient.IniSound.Find(ThrusterConstants.InteriorSoundName);
                    InteriorSound?.AddRef();
                }
            }
            Stop();
        }
    }

    public ClientShip Ship;

    public Vector Position;

    public bool Exterior;

    public ArchetypeClient.SoundArchetype? InteriorSound;

    public ArchetypeClient.SoundArchetype? ExteriorSound;

    public ThrusterSound(ClientShip ship) : base(true)
    {
        this.Ship = ship;
        Exterior = true;

        ExteriorSound = ArchetypeClient.IniSound.Find(ThrusterConstants.ExteriorSoundName);
        ExteriorSound?.AddRef();

        if (this.Ship.OwnerPlayer() == Player.ClientId)
        {
            InteriorSound = ArchetypeClient.IniSound.Find(ThrusterConstants.InteriorSoundName);
            InteriorSound?.AddRef();
        }

        Looping = true;
    }

    public override void Delete()
    {
        ExteriorSound?.Release();
        InteriorSound?.Release();
        base.Delete();
    }

    public void Update()
    {
        if (CurrentSound() == null)
        {
            return;
        }

        Vector sum = new Vector(0.0f, 0.0f, 0.0f);
        float force = 0.0f;
        int count = 0;
        foreach (ClientEquip clientEquip in Ship.ClientEquipment)
        {
            Equip equipment = clientEquip.RequiredEquipment;
            if (equipment.GetType() == EquipType.Thruster && equipment.IsFunctioning() && ((ThrusterEquip)equipment).CouldThrust())
            {
                ThrusterEquip thruster = (ThrusterEquip)equipment;
                float thrust = thruster.GetThrust();
                Vector point = default;
                thruster.GetConnectionPosition(ref point);
                count++;
                sum += point;
                force += thrust;
            }
        }

        if (count != 0 && force > 0.0f)
        {
            sum /= (float)count;
            Position = sum;
            if (!IsOn())
            {
                PlayFrom(CurrentSound(), 0);
            }

            float level;
            if (force < ThrusterConstants.MinVolumeForce)
            {
                level = 0.0f;
            }
            else if (force > ThrusterConstants.MaxVolumeForce)
            {
                level = 1.0f;
            }
            else
            {
                level = (force - ThrusterConstants.MinVolumeForce) /
                    (ThrusterConstants.MaxVolumeForce - ThrusterConstants.MinVolumeForce);
            }
            SetVolume((float)(Math.Log10(level * 0.8 + 0.2) * 10.0));

            SetExterior(!(Ship.GetId() == Player.ShipId && Space.IsInside()));
        }
        else if (IsOn())
        {
            Stop();
        }
    }

    public override bool Is3D => Exterior;

    protected override Vector WorldPosition => Position;

    public override void Describe(ref SoundSourceState state)
    {
        base.Describe(ref state);
        state.Velocity = ClientSoundManager.ToAudio(Ship.GetVelocity());
        state.Cone = new((uint)FloatToLong(ThrusterConstants.InsideConeAngle), (uint)FloatToLong(ThrusterConstants.OutsideConeAngle),
            ClientSoundManager.ToAudio(Ship.GetOrientation().GetK()), ThrusterConstants.OutsideConeAttenuation);
    }
}
