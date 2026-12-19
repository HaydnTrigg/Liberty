using System;
using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcMakeNewFormationDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.MakeNewFormation;
    }

    public Formation? Formation;
    private Formation RequiredFormation => Formation ?? throw new InvalidOperationException("The directive names no formation.");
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

    public override void Read(IniReader ini)
    {
        AddFollowers = false;
        Formation = Formation.Find(NicknameId.Create(ini.GetString(0)));
        if (Formation == null)
        {
            return;
        }

        for (uint valueIndex = 1; !ini.IsEmpty(valueIndex); valueIndex++)
        {
            string member = ini.GetString(valueIndex);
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
