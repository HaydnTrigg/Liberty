using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class MissionVendorButton : RoomButton
{
    public override void Delete()
    {
        ((NeuroNetMissionVendor?)WindowManager.Find("NN_MissionVendor"))?.Close();
        base.Delete();
    }

    public override void Activate()
    {
        WindowManager.CreateWindow("NN_MissionVendor", "NN_MissionVendor", null, null);
        Mouse.IsEnabled = true;
    }
}
