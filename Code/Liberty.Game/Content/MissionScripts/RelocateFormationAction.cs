using System;
using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RelocateFormationAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public RelocateFormationAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        float z = ini.GetFloat(3);
        float y = ini.GetFloat(2);
        float x = ini.GetFloat(1);
        Transform.Translation = new Vector(x, y, z);
        TriggerAction.ReadOrientation(ini, 4, ref Transform);
    }

    public override void Execute()
    {
        NpcShip? leader = Mission.FindShip(Ship);
        if (leader == null || ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        List<NpcDirectives> followers = NpcGroups.CollectFollowers(leader.Leader);

        Formation? formation = leader.Formation;
        foreach (NpcDirectives follower in followers)
        {
            Vector offset = default;
            Matrix3 orientation = default;
            (formation ?? throw new InvalidOperationException("The leader has no formation.")).GetPlacement(follower.FormationPosition, ref offset, ref orientation);

            Transform place = Transform;
            place.Translation = Transform.RotateTranslate(offset);
            place.Orientation = Transform.Orientation * orientation;

            SystemId system = Mission.OwnerSystem.GetId();
            NpcGroups.RelocateShip(follower.GetId(), system, place.Translation, place.Orientation);
        }
    }
}
