using System;
using System.Collections.Generic;
using Liberty.Client.Audio;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientGun : ClientLauncher
{
    public Sound.Source? TurretSound;

    public ClientGun(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        TurretSound = null;

        if (!RequiredClientArchetype.TurretSound.IsEmpty() && ClientSoundManager.IsAvailable)
        {
            Sound.AddArchetypeReference(RequiredClientArchetype.TurretSound);
            TurretSound = new Sound.Source3D();
            TurretSound.SetLoop(true);
            TurretSound.Attach(RequiredGun.GetRootIndex(), Transform.Identity);
        }
    }

    protected override void Destruct()
    {
        if (TurretSound != null)
        {
            TurretSound.Stop();
            TurretSound.Release();
        }
        base.Destruct();
    }

    public override void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification)
        {
            if (OwnerIsLivingPlayer())
            {
                GunEquip gun = RequiredGun;
                if (gun.GunArchetype().AutoTurret)
                {
                    Messaging.Say(s_turretDestroyed);
                }
                else if (gun.MunitionArchetype().IsGuided())
                {
                    Messaging.Say(s_launcherDestroyed);
                }
                else
                {
                    Messaging.Say(s_gunDestroyed);
                }
            }
            if (TurretSound != null)
            {
                TurretSound.Stop();
                TurretSound.Attach(-1, Transform.Identity);
                if (!RequiredClientArchetype.TurretSound.IsEmpty())
                {
                    Sound.ReleaseArchetype(RequiredClientArchetype.TurretSound);
                }
            }
        }

        base.Notify(notification);
    }

    public override bool Update(float deltaTime)
    {
        if (Equipment != null && TurretSound != null)
        {
            if (RequiredGun.IsJointInMotion())
            {
                TurretSound.PlayFrom(ArchetypeClient.IniSound.Find(RequiredClientArchetype.TurretSound), 0);
            }
            else
            {
                TurretSound.Stop();
                TurretSound.Attach(-1, Transform.Identity);
            }
        }

        return base.Update(deltaTime);
    }

    public override bool Fire(in Vector target)
    {
        bool fired = base.Fire(target);
        if (fired && !RequiredMunition.IsGuided())
        {
            LaunchBeams(target);
        }
        return fired;
    }

    public override void Fired(in Vector target)
    {
        if (Equipment != null)
        {
            FireEffects();
            if (!GameMode.IsSinglePlayer())
            {
                RequiredLauncher.ConsumeFireResources();
            }
            CurrentSystem.OnPlayerFired(Owner.GetId());
            if (Owner.OwnerPlayer() != ClientId.None)
            {
                RequiredGun.SetTargetPoint(target);
            }
            if (!RequiredMunition.IsGuided())
            {
                LaunchBeams(target);
            }
        }
    }

    public void LaunchBeams(in Vector target)
    {
        List<ProjectileLaunchInfo> launches = RequiredLauncher.ComputeLaunchInfo(target);
        uint count = (uint)launches.Count;
        for (uint barrelIndex = 0; barrelIndex < count; barrelIndex++)
        {
            ClientBeam beam = new ClientBeam();
            Archetype.Projectile projectile = RequiredProjectileArchetype;
            projectile.Load();
            beam.MakeCommonObject(projectile);
            projectile.Release();

            Projectile.CreateParameters parameters = new Projectile.CreateParameters();
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.OwnerPlayer = Player.ClientId;
            parameters.Id = ObjectId.None;
            parameters.Position = launches[(int)barrelIndex].Position;
            parameters.Orientation = launches[(int)barrelIndex].Orientation;
            parameters.Velocity = launches[(int)barrelIndex].Velocity;
            parameters.Owner = RequiredEquipment.GetOwner().GetId();
            beam.CommonBeam().Initialize(parameters);

            bool isPlayerShot = false;
            Vector position = default;
            Vector velocity = default;
            if (Owner == Space.GetPlayer())
            {
                isPlayerShot = true;
                RequiredLauncher.ComputeProjectilePositionAndVelocityOneBarrel(ref position, ref velocity, (int)barrelIndex, target);
            }
            else
            {
                velocity = parameters.Velocity;
            }
            beam.Start(velocity, isPlayerShot);
            ((ArchetypeClient.Root)projectile.RequiredClientObject).Load();
            ObjectDatabase.Add(beam, false);
        }
    }

    internal static readonly uint s_gunDestroyed = NicknameId.Create("gun_destroyed");

    internal static readonly uint s_launcherDestroyed = NicknameId.Create("launcher_destroyed");

    internal static readonly uint s_turretDestroyed = NicknameId.Create("turret_destroyed");

    public GunEquip RequiredGun => (GunEquip)RequiredEquipment;

    public new ArchetypeClient.Gun RequiredClientArchetype => RequiredEquipment.GetArchetype().RequireClientObject<ArchetypeClient.Gun>();

    public Archetype.Munition RequiredMunition => (Archetype.Munition)RequiredProjectileArchetype;
}
