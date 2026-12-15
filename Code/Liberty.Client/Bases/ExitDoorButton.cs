using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ExitDoorButton : RoomButton
{
    public ExitDoorState State = ExitDoorState.Idle;

    public bool Launch = false;

    public float Time;

    public override void Activate()
    {
        if (State == ExitDoorState.Idle)
        {
            State = ExitDoorState.FadingOut;
            Time = 0.0f;
            ScreenFade.Fade(1.0f, (float)(1.0 / ScreenFade.Duration));
            Mouse.SetEnabled(false);
            LocationController.Instance.PlayRoomSounds(Location);
        }
    }

    public override void Update(float deltaTime)
    {
        if (State == ExitDoorState.Idle)
        {
            return;
        }

        if (State == ExitDoorState.FadingOut)
        {
            Time += deltaTime;
            if (Time >= ScreenFade.Duration)
            {
                State = ExitDoorState.FadedOut;
                Mouse.SetEnabled(true);
                ScreenFade.SetAlpha(1.0f);
            }
        }
        else if (State == ExitDoorState.FadedOut)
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
            State = ExitDoorState.Idle;
        }
    }
}
