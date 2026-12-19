namespace Liberty.Client.Bases;

public class RoomScriptList
{
    public const int Capacity = 16;

    public readonly string?[] Names = new string?[Capacity];
    public readonly bool[] Loop = new bool[Capacity];
    public int Count;
}
