namespace Liberty.Game.Content;

public class PlayerShipInfo : NpcDirectivesInfo
{
    public PlayerShipInfo()
    {
        Ship = ObjectId.None;
    }

    public ObjectId Ship;
}
