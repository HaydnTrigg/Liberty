using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcFollowPlayerDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.MakeNewFormation;
    }

    public Formation? Formation;
    public List<string> Members = new();

    public override bool Execute(NpcDirectives npc)
    {
        SystemInfo? system = npc.GetSystem();
        bool result = true;
        if (Formation == null || Formation.Positions.Count == 0 || system == null)
        {
            npc.NextDirective();
            return result;
        }

        uint lastPosition = (uint)Formation.Positions.Count - 1;
        uint leaderPosition = Formation.IsPlayerPosition(lastPosition) ? lastPosition : unchecked((uint)-1);

        uint positionIndex = 0;
        foreach (string member in Members)
        {
            NpcShip? ship = system.FindNpcShip(member);
            if (ship == null || ship.GetId() == npc.GetId())
            {
                continue;
            }

            if (NpcDirectives.IsFollower(ship))
            {
                NpcGroups.BreakFormation(ship);
            }

            ShipAi.FollowDirective follow = new();
            follow.Target = npc.GetId();
            follow.Distance = 1000.0f;
            follow.Offset = Formation.GetPosition(positionIndex) - Formation.GetPosition(leaderPosition);
            positionIndex++;

            ship.CancelDirectives();
            NpcDirective.SetDefaultPriority(follow, ship);
            result = ship.SubmitDirective(follow);
        }

        npc.NextDirective();
        return result;
    }

    public override void Read(IniReader ini)
    {
        Formation = Formation.Find(NicknameId.Create(ini.GetString(0)));
        if (Formation == null)
        {
            return;
        }

        int count = Formation.Positions.Count;
        if (count == 0)
        {
            return;
        }

        for (int valueIndex = 1; valueIndex <= count + 1; valueIndex++)
        {
            if (!ini.IsEmpty((uint)valueIndex))
            {
                Members.Add(NameLimits.Cut(ini.GetString((uint)valueIndex), NameLimits.Nickname));
            }
        }
    }
}
