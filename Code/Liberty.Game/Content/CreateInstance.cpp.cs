
namespace Liberty.Game.Content;
using static Liberty.Game.Content.CreateInstance_cpp;

public static partial class Globals
{
    public static IDLL? CreateInstance(uint id, string? name, Pub.Controller.CreateParms? parms)
    {
        if (CRuntime.StrICmp(name, "GameSupport") == 0)
        {
            return new GameSupport(id);
        }
        if (CRuntime.StrICmp(name, "SpaceSupport") == 0)
        {
            return new SpaceSupport(id);
        }
        if (CRuntime.StrICmp(name, BaseSupport.NAME) == 0)
        {
            return new BaseSupport(id);
        }
        if (CRuntime.StrICmp(name, "DestroyMission") == 0)
        {
            return new DestroyMission(id, parms);
        }
        if (CRuntime.StrICmp(name, "SpacePop") == 0)
        {
            return new SpacePop(id);
        }
        if (CRuntime.StrICmp(name, BasePop.NAME) == 0)
        {
            return new BasePop(id);
        }
        if (CRuntime.StrICmp(name, StoryLauncher.NAME) == 0)
        {
            return new StoryLauncher(id, parms);
        }
        if (CRuntime.StrICmp(name, Story.NAME) == 0)
        {
            return new Story(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission01a.NAME) == 0)
        {
            return new Mission01a(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission01b.NAME) == 0)
        {
            return new Mission01b(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission02.NAME) == 0)
        {
            return new Mission02(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission03.NAME) == 0)
        {
            return new Mission03(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission04.NAME) == 0)
        {
            return new Mission04(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission05.NAME) == 0)
        {
            return new Mission05(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission06.NAME) == 0)
        {
            return new Mission06(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission07.NAME) == 0)
        {
            return new Mission07(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission08.NAME) == 0)
        {
            return new Mission08(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission09.NAME) == 0)
        {
            return new Mission09(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission10.NAME) == 0)
        {
            return new Mission10(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission11.NAME) == 0)
        {
            return new Mission11(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission12.NAME) == 0)
        {
            return new Mission12(id, parms);
        }
        if (CRuntime.StrICmp(name, Mission13.NAME) == 0)
        {
            return new Mission13(id, parms);
        }
        if (CRuntime.StrICmp(name, GenericMission.NAME) == 0)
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

internal static partial class CreateInstance_cpp
{
}
