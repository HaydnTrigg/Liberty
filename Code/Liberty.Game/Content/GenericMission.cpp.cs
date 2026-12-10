
namespace Liberty.Game.Content;

public partial class GenericMission
{
    public GenericMission(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        INI_Reader ini = new();
        OpenDataIni(((GenericMissionCreateParms)parms!).file, ini);
        base.read_ini(ini);
        ini.close();
    }
}
