
namespace Liberty.Game.Content;
using static Liberty.Game.Content.StoryLauncher_cpp;

public partial class StoryLauncher
{
    public StoryLauncher(uint id, Pub.Controller.CreateParms? parms)
    {
        this.id = id;
        Pub.Controller.SetHeartbeatInterval(this.id, -1.0f);

        using INI_Reader ini = new();
        OpenDataIni("missions\\specific_npc.ini", ini);
        while (ini.read_header())
        {
            if (ini.is_header("NPC"))
            {
                NpcCharacter npc = new();
                ID_String nickname = new();
                ReadNpcCharacter(ref nickname, npc, ini);
                g_npc_characters.insert(new StdPair<uint, NpcCharacter>(nickname.id, npc));
            }
        }
    }

    protected override void Destruct()
    {
        g_npc_characters.clear();
        base.Destruct();
    }

    public override void handle_message(int message, object? data)
    {
        if (message == (int)CONTROLLER_MSG_LOGIN)
        {
            MissionCreateParms parms = new();
            parms.client = (uint)data!;
            parms.owner = null;

            string path = Text.Fit(global::System.IO.Path.Combine(global::System.AppContext.BaseDirectory, "Content.dll"),
                CRuntime.MAX_PATH - 1);
            Pub.Controller.Create(path, Story.NAME, parms, Pub.Controller.PRIORITY.PRIORITY_NORMAL);
        }
    }
}

internal static partial class StoryLauncher_cpp
{
}
