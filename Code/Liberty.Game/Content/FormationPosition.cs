namespace Liberty.Game.Content;

public class FormationPosition
{
    public FormationPosition(in Vector position, in Matrix3 orientation, bool player)
    {
        Position = position;
        Orientation = orientation;
        Player = player;
    }

    public Vector Position;
    public Matrix3 Orientation;
    public bool Player;
}
