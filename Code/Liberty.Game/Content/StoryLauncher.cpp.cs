
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class StoryLauncher
{
    public StoryLauncher(uint id)
    {
        this.id = id;
        Pub.Controller.SetHeartbeatInterval(this.id, -1.0f);

        INI_Reader ini = new();
        OpenDataIni("missions\\specific_npc.ini", ini);
        while (ini.read_header())
        {
            if (ini.is_header("NPC"))
            {
                NpcCharacter npc = new();
                ID_String nickname = new();
                ReadNpcCharacter(ref nickname, npc, ini);
                ContentModule.Current.g_npc_characters.TryAdd(nickname.id, npc);
            }
        }
    }

    protected override void Destruct()
    {
        ContentModule.Current.g_npc_characters.Clear();
        base.Destruct();
    }

    public override void handle_message(int message, object? data)
    {
        if (message == (int)CONTROLLER_MSG_LOGIN)
        {
            MissionCreateParms parms = new();
            parms.client = (uint)data!;
            parms.owner = null;

            Pub.Controller.Create("Content.dll", Story.NAME, parms, Pub.Controller.PRIORITY.PRIORITY_NORMAL);
        }
    }
}
