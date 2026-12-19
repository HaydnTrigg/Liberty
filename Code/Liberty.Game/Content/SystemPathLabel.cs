namespace Liberty.Game.Content;

public class SystemPathLabel
{
    public class Ends
    {
        public Vector Start;
        public Vector End;
    }

    public uint Zone;
    public IdString Label = new();
    public VectorSet<uint> Indices = new();
    public SystemPathLabel.Ends AxisEnds = new();
    public bool IsTradeRoute;
}
