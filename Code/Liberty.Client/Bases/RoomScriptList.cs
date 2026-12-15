namespace Liberty.Client.Bases;

public class RoomScriptList
{
    public const int Capacity = 16;

    public string?[] Names = new string?[Capacity];
    public bool[] Loop = new bool[Capacity];
    public int Count;
}
