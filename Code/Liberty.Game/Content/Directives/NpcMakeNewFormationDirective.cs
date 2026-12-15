using System;
using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Directives;

public class NpcMakeNewFormationDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.MakeNewFormation;
    }

    public Formation? Formation;
    private Formation RequiredFormation => Formation ?? throw new System.InvalidOperationException("The directive names no formation.");
    public List<string> Members = new();
    public bool AddFollowers;

    public override bool Execute(NpcDirectives npc)
    {
        SystemInfo? system = npc.GetSystem();
        if (system != null)
        {
            List<NpcDirectives> ships = [npc];

            foreach (string member in Members)
            {
                NpcShip? ship = system.FindNpcShip(member);
                if (ship != null && ship.GetId() != npc.GetId())
                {
                    ship.CancelDirectives();
                    ships.Add(ship);
                }
            }

            NpcGroups.FormShips(ships, RequiredFormation, AddFollowers);
        }

        npc.NextDirective();
        return true;
    }

    public override void Read(IniFileReader ini)
    {
        AddFollowers = false;
        Formation = Formation.Find(NicknameId.Create(ini.GetValueString(0)));
        if (Formation == null)
        {
            return;
        }

        for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            string member = ini.GetValueString(valueIndex);
            if (string.Equals(member, "ADD_FOLLOWERS", StringComparison.OrdinalIgnoreCase))
            {
                AddFollowers = true;
            }
            else
            {
                Members.Add(NameLimits.Cut(member, NameLimits.Nickname));
            }
        }
    }
}
