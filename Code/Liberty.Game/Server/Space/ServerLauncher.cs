using System.Collections.Generic;

namespace Liberty.Game.Server.Space;

public abstract class ServerLauncher : ServerEquipment
{
    public ServerLauncher(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
        LastDamageTime = 0.0;
    }

    public abstract bool Fire(in Vector target);

    public abstract bool FireRemote(in Vector target);

    public double LastDamageTime;

    public virtual void FireForward(ClientId client)
    {
        Fire(ForwardTarget(RequiredEquipment));
    }

    public bool CanFireRemote()
    {
        if (Equipment == null || Equipment.IsDestroyed() || Owner.IsDead())
        {
            return false;
        }

        LauncherEquip launcher = (LauncherEquip)Equipment;
        if (!GameMode.IsSinglePlayer())
        {
            if (!launcher.AmmoNeedsMet())
            {
                return false;
            }

            launcher.ConsumeFireResources();
        }

        ClientId client = Owner.CommonSimpleObject().GetOwnerPlayer();
        ObjectId ship = Owner.GetId();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, ship))
        {
            Archetype.Projectile projectile = launcher.RequiredProjectile;
            if (projectile.RequiresAmmo)
            {
                uint count = launcher.GetProjectilesPerFire();
                ServerModule.Current.Players[client].RemoveCargo(projectile.GetId(), (int)count, 1.0f, false);
            }
        }
        return true;
    }

    internal static Vector ForwardTarget(Equip equipment)
    {
        LauncherEquip launcher = (LauncherEquip)equipment;
        Vector direction = launcher.GetAverageBarrelWorldDirection();
        direction.Resize(1.0e10f);
        return launcher.GetAverageBarrelWorldPosition() + direction;
    }

    internal static List<ProjectileLaunchInfo> LaunchInfo(LauncherEquip launcher, in Vector target)
    {
        return launcher.ComputeLaunchInfo(target);
    }

    internal static void FillLaunch(CounterMeasureLaunch launch, ProjectileLaunchInfo launchInfo)
    {
        launch.Position = launchInfo.Position;
        launch.Orientation = launchInfo.Orientation;
        launch.Velocity = launchInfo.Velocity;
    }

    internal static void FillLaunch(MineLaunch launch, ProjectileLaunchInfo launchInfo)
    {
        launch.Position = launchInfo.Position;
        launch.Orientation = launchInfo.Orientation;
        launch.Velocity = launchInfo.Velocity;
    }

    internal static void FillLaunch(MunitionLaunch launch, ProjectileLaunchInfo launchInfo)
    {
        launch.Position = launchInfo.Position;
        launch.Orientation = launchInfo.Orientation;
        launch.Velocity = launchInfo.Velocity;
    }

    internal static void FillLaunch(ProjectileLaunch launch, ProjectileLaunchInfo launchInfo)
    {
        launch.Position = launchInfo.Position;
        launch.Orientation = launchInfo.Orientation;
        launch.Velocity = launchInfo.Velocity;
    }
}
