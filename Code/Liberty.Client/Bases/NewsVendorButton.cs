using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class NewsVendorButton : RoomButton
{
    public override void Delete()
    {
        CloseNews();
        base.Delete();
    }

    public override void Activate()
    {
        CloseNews();
        WindowManager.CreateWindow("NN_News", "NN_News", null, null);
    }

    internal static void CloseNews()
    {
        if (WindowManager.Find("NN_News") is { } news)
        {
            NavBar.ResumePendingEntry(false);
            WindowManager.Destroy(news);
        }
    }
}
