using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class StoryLauncher : ContentObject
{
    public const string Name = "StoryLauncher";

    public uint Id;

    public StoryLauncher(uint id)
    {
        this.Id = id;
        Controllers.SetHeartbeatInterval(this.Id, -1.0f);

        IniReader ini = new();
        ContentData.OpenIni("missions\\specific_npc.ini", ini);
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("NPC"))
            {
                NpcCharacter npc = new();
                IdString nickname = new();
                NpcCharacter.Read(ref nickname, npc, ini);
                ContentModule.Current._npcCharacters.TryAdd(nickname.Id, npc);
            }
        }
    }

    protected override void Destruct()
    {
        ContentModule.Current._npcCharacters.Clear();
        base.Destruct();
    }

    public override void HandleMessage(ControllerMessage message)
    {
        if (message is LoginMessage login)
        {
            MissionCreateParameters parameters = new();
            parameters.Client = login.Client;
            parameters.Owner = null;

            Controllers.Create("Content.dll", Story.Name, parameters, Controllers.Priority.PriorityNormal);
        }
    }
}
