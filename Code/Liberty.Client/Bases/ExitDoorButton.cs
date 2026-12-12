using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ExitDoorButton : RoomButton
{
    public int State = 0;

    public bool Launch = false;

    public float Time;

    public override void Activate()
    {
        if (State == 0)
        {
            State = 1;
            Time = 0.0f;
            ScreenFade.Fade(1.0f, (float)(1.0 / ScreenFade.Duration));
            Mouse.SetEnabled(false);
            LocationController.Instance.PlayRoomSounds(Location);
        }
    }

    public override void Update(float deltaTime)
    {
        if (State == 0)
        {
            return;
        }

        if (State == 1)
        {
            Time += deltaTime;
            if (Time >= ScreenFade.Duration)
            {
                State = 2;
                Mouse.SetEnabled(true);
                ScreenFade.SetAlpha(1.0f);
            }
        }
        else if (State == 2)
        {
            if (!Launch)
            {
                LocationController.Instance.GoToLocationLater(Location, 0.0f, false);
            }
            else
            {
                ShipObject? ship = ShipObject.GetPlayer();
                if (ship != null)
                {
                    ship.Launch();
                }
                else
                {
                    BaseSupport.EndInSpaceflight();
                }
            }
            State = 0;
        }
    }
}
