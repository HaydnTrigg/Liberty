using System;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class NeuroNetPathObjectFinder : StarSystems.SystemObjectEnumerator
{
    public NeuroNetPathObjectFinder(string name)
    {
        this.Name = NameLimits.Cut(name, NameLimits.Nickname);
        Found = false;
    }

    public override bool Invoke(StarSystems.SystemObject systemObject)
    {
        if (Found || !string.Equals(systemObject.Nickname, Name, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        Position = systemObject.Position;
        Found = true;
        return false;
    }

    public string Name;

    public Vector Position;

    public bool Found;
}
