using System.Collections.Generic;
using Liberty.Client.Audio;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientGun : ClientLauncher
{
    public GunEquip? Gun()
    {
        return (GunEquip?)Equipment;
    }

    public new ArchetypeClient.Gun? ClientArchetype()
    {
        return (ArchetypeClient.Gun?)Equipment!.GetArchetype()!.ClientObject;
    }

    public Archetype.Munition? Munition()
    {
        return Equipment != null ? Gun()!.MunitionArchetype() : null;
    }

    public Sound.Source? TurretSound;

    public ClientGun(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        TurretSound = null;

        if (!ClientArchetype()!.TurretSound.IsEmpty() && ClientSoundManager.Current != null)
        {
            Sound.AddArchetypeReference(ClientArchetype()!.TurretSound);
            TurretSound = new Sound.Source3D();
            TurretSound.SetLoop(true);
            TurretSound.Attach(Gun()!.GetRootIndex(), Transform.Identity);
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

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting)
        {
            if (OwnerIsLivingPlayer())
            {
                GunEquip? gun = this.Gun();
                if (gun!.GunArchetype()!.AutoTurret)
                {
                    Messaging.Say(s_turretDestroyed);
                }
                else if (gun.MunitionArchetype()!.IsGuided())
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
                if (!ClientArchetype()!.TurretSound.IsEmpty())
                {
                    Sound.ReleaseArchetype(ClientArchetype()!.TurretSound);
                }
            }
        }

        base.Notify(@event, data);
    }

    public override bool Update(float deltaTime)
    {
        if (Equipment != null && TurretSound != null)
        {
            if (Gun()!.IsJointInMotion())
            {
                TurretSound.PlayFrom(ArchetypeClient.IniSound.Find(ClientArchetype()!.TurretSound), 0);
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
        if (fired && !Munition()!.IsGuided())
        {
            LaunchBeams(target);
        }
        return fired;
    }

    public override void Fired(in Vector target)
    {
        LauncherEquip? launcher = this.Launcher();
        if (launcher != null)
        {
            FireEffects();
            if (!GameMode.IsSinglePlayer())
            {
                launcher.ConsumeFireResources();
            }
            CurrentSystem.OnPlayerFired(Owner!.GetId());
            if (Owner.OwnerPlayer() != 0)
            {
                Gun()!.SetTargetPoint(target);
            }
            if (!Munition()!.IsGuided())
            {
                LaunchBeams(target);
            }
        }
    }

    public void LaunchBeams(in Vector target)
    {
        List<ProjectileLaunchInfo> launches = Launcher()!.ComputeLaunchInfo(target);
        uint count = (uint)launches.Count;
        for (uint barrelIndex = 0; barrelIndex < count; barrelIndex++)
        {
            ClientBeam beam = new ClientBeam();
            Archetype.Projectile? projectile = ProjectileArchetype();
            projectile!.Load();
            beam.MakeCommonObject(projectile);
            projectile.Release();

            Projectile.CreateParameters parameters = new Projectile.CreateParameters();
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.OwnerPlayer = Player.ClientId;
            parameters.Id = 0;
            parameters.Position = launches[(int)barrelIndex].Position;
            parameters.Orientation = launches[(int)barrelIndex].Orientation;
            parameters.Velocity = launches[(int)barrelIndex].Velocity;
            parameters.Owner = Equipment!.GetOwner()!.GetId();
            beam.CommonBeam()!.Initialize(parameters);

            bool isPlayerShot = false;
            Vector position = default;
            Vector velocity = default;
            if (Owner == Space.GetPlayer())
            {
                isPlayerShot = true;
                Launcher()!.ComputeProjectilePositionAndVelocityOneBarrel(ref position, ref velocity, (int)barrelIndex, target);
            }
            else
            {
                velocity = parameters.Velocity;
            }
            beam.Start(velocity, isPlayerShot);
            ((ArchetypeClient.Root)projectile.ClientObject!).Load();
            ObjectDatabase.Add(beam, false);
        }
    }

    internal static readonly uint s_gunDestroyed = NicknameId.Create("gun_destroyed");

    internal static readonly uint s_launcherDestroyed = NicknameId.Create("launcher_destroyed");

    internal static readonly uint s_turretDestroyed = NicknameId.Create("turret_destroyed");
}
