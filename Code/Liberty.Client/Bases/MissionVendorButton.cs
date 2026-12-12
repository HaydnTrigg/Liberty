using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class MissionVendorButton : RoomButton
{
    protected override void Destruct()
    {
        NeuroNetMissionVendor? vendor = (NeuroNetMissionVendor?)WindowManager.Find("NN_MissionVendor");
        if (vendor != null)
        {
            vendor.Close();
        }
        base.Destruct();
    }

    public override void Activate()
    {
        WindowManager.CreateWindow("NN_MissionVendor", "NN_MissionVendor", null, null);
        Mouse.SetEnabled(true);
    }
}
