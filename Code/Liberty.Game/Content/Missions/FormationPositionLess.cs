namespace Liberty.Game.Content.Missions;

public class FormationPositionLess
{
    public bool Invoke(MissionShip left, MissionShip right)
    {
        NpcShip? first = Mission.FindShip(left.Nickname);
        NpcShip? second = Mission.FindShip(right.Nickname);
        if (first == null || second == null)
        {
            return false;
        }
        return first.GetFormationPosition() < second.GetFormationPosition();
    }

    public required Mission Mission;
}
