using Liberty.Game.Content.MissionScripts;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class GenericMission : MissionBase
{
    public const string Name = "GenericMission";

    public GenericMission(uint id, Controllers.CreateParameters parameters) : base(id, parameters)
    {
        IniReader ini = new();
        ContentData.OpenIni(((GenericMissionCreateParameters)parameters).File, ini);
        base.ReadIni(ini);
        ini.Close();
    }
}
