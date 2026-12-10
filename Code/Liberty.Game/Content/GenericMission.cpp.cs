
namespace Liberty.Game.Content;
using static Liberty.Game.Content.GenericMission_cpp;

public partial class GenericMission
{
    public GenericMission(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        using INI_Reader ini = new();
        OpenDataIni(((GenericMissionCreateParms)parms!).file, ini);
        base.read_ini(ini);
        ini.close();
    }
}

internal static partial class GenericMission_cpp
{
}
