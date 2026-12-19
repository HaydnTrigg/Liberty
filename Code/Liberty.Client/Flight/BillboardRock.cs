namespace Liberty.Client.Flight;

public class BillboardRock
{
    public Vector Position;
    public float Size;
    public float Alpha;
    public bool Shown;
    public readonly bool[] Flips = new bool[4];
    public float IndexFraction;
}
