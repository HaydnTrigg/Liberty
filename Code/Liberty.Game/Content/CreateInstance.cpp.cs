
namespace Liberty.Game.Content;
using System;

public static partial class Globals
{
    public static IDLL? CreateInstance(uint id, string? name, Pub.Controller.CreateParms? parms)
    {
        if (string.Equals(name, GameSupport.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new GameSupport(id);
        }
        if (string.Equals(name, SpaceSupport.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new SpaceSupport(id);
        }
        if (string.Equals(name, BaseSupport.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new BaseSupport();
        }
        if (string.Equals(name, DestroyMission.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new DestroyMission(id, parms);
        }
        if (string.Equals(name, SpacePop.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new SpacePop(id);
        }
        if (string.Equals(name, BasePop.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new BasePop(id);
        }
        if (string.Equals(name, StoryLauncher.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new StoryLauncher(id);
        }
        if (string.Equals(name, Story.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Story(id, parms);
        }
        if (string.Equals(name, Mission01a.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission01a(id, parms);
        }
        if (string.Equals(name, Mission01b.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission01b(id, parms);
        }
        if (string.Equals(name, Mission02.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission02(id, parms);
        }
        if (string.Equals(name, Mission03.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission03(id, parms);
        }
        if (string.Equals(name, Mission04.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission04(id, parms);
        }
        if (string.Equals(name, Mission05.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission05(id, parms);
        }
        if (string.Equals(name, Mission06.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission06(id, parms);
        }
        if (string.Equals(name, Mission07.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission07(id, parms);
        }
        if (string.Equals(name, Mission08.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission08(id, parms);
        }
        if (string.Equals(name, Mission09.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission09(id, parms);
        }
        if (string.Equals(name, Mission10.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission10(id, parms);
        }
        if (string.Equals(name, Mission11.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission11(id, parms);
        }
        if (string.Equals(name, Mission12.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission12(id, parms);
        }
        if (string.Equals(name, Mission13.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission13(id, parms);
        }
        if (string.Equals(name, GenericMission.NAME, StringComparison.OrdinalIgnoreCase))
        {
            return new GenericMission(id, parms);
        }
        return null;
    }

    public static void DestroyInstance(IDLL? instance)
    {
        instance?.Delete();
    }
}
