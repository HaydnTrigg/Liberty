
namespace Liberty.Client;
using static Liberty.Client.RoomVendorButtons_cpp;

public partial class RoomButton
{
    public void set(uint location, int type)
    {
        this.location = location;
        this.type = type;
    }
}

public partial class ExitDoorButton
{
    public override void activate()
    {
        if (state == 0)
        {
            state = 1;
            time = 0.0f;
            FadeToBlack_Fade(1.0f, (float)(1.0 / fadeTime));
            Mouse_SetEnabled(false);
            locationController.play_room_sounds(location);
        }
    }

    public override void update(float dt)
    {
        if (state == 0)
        {
            return;
        }

        if (state == 1)
        {
            time += dt;
            if (time >= fadeTime)
            {
                state = 2;
                Mouse_SetEnabled(true);
                FadeToBlack_SetAlpha(1.0f);
            }
        }
        else if (state == 2)
        {
            if (launch == 0)
            {
                locationController.go_to_location_later(location, 0.0f, false);
            }
            else if (launch == 1)
            {
                ShipObject? ship = ShipObject_GetPlayer();
                if (ship != null)
                {
                    ship.launch();
                }
                else
                {
                    Support_EndInSpaceflight();
                }
            }
            state = 0;
        }
    }
}

public partial class NewsVendorButton
{
    protected override void Destruct()
    {
        CloseNews();
        base.Destruct();
    }

    public override void activate()
    {
        CloseNews();
        Win3D_CreateWindow("NN_News", "NN_News", null, 0);
    }
}

public partial class MissionVendorButton
{
    protected override void Destruct()
    {
        NN_MissionVendor? vendor = (NN_MissionVendor?)Win3D_Find("NN_MissionVendor");
        if (vendor != null)
        {
            vendor.close();
        }
        base.Destruct();
    }

    public override void activate()
    {
        Win3D_CreateWindow("NN_MissionVendor", "NN_MissionVendor", null, 0);
        Mouse_SetEnabled(true);
    }
}

internal static partial class RoomVendorButtons_cpp
{
    internal static void CloseNews()
    {
        Win3D? news = Win3D_Find("NN_News");
        if (news != null)
        {
            NavBar_ResumePendingEntry(false);
            Win3D_Destroy(news);
        }
    }
}
