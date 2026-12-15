using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;

namespace Liberty.Game.Content.Space;

public class SpawnLocation
{
    public bool Nearby;
    public SpawnZoneKind ZoneKind;
    public uint Controller;
    [AllowNull]
    public ControlledObject PlayerShip
    {
        get => field ?? throw new InvalidOperationException("The spawn location has no player ship.");
        set;
    }
    public Transform Transform = Transform.Identity;
    public Vector Velocity;
    public List<SpawnObstacle> Obstacles = new();

    public SpawnLocation(bool nearby, SpawnZoneKind zoneKind, uint controller, ControlledObject? playerShip, Transform transform, Vector velocity, List<SpawnObstacle> obstacles)
    {
        this.Nearby = nearby;
        this.ZoneKind = zoneKind;
        this.Controller = controller;
        this.PlayerShip = playerShip;
        this.Transform = transform;
        this.Velocity = velocity;
        this.Obstacles.AddRange(obstacles);
    }
}
