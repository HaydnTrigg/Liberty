using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class NewsVendorButton : RoomButton
{
    protected override void Destruct()
    {
        CloseNews();
        base.Destruct();
    }

    public override void Activate()
    {
        CloseNews();
        WindowManager.CreateWindow("NN_News", "NN_News", null, null);
    }

    internal static void CloseNews()
    {
        Window3D? news = WindowManager.Find("NN_News");
        if (news != null)
        {
            NavBar.ResumePendingEntry(false);
            WindowManager.Destroy(news);
        }
    }
}
