
namespace Liberty.Game.Common;

public partial class costume
{
    public uint id;
    public int gender;

    public bodypart?[] parts = new bodypart?[4];
    public bodypart? body { get => parts[0]; set => parts[0] = value; }
    public bodypart? head { get => parts[1]; set => parts[1] = value; }
    public bodypart? leftHand { get => parts[2]; set => parts[2] = value; }
    public bodypart? rightHand { get => parts[3]; set => parts[3] = value; }
    public accessory?[] accessory = new accessory?[8];
    public int accessories;
}

public partial class CostumeDescriptions
{
    public uint find_costume_id(string? name)
    {
        uint id = 0;
        costume? found = find_costume(name);
        if (found != null)
        {
            id = found.id;
        }
        return id;
    }

    public string? get_part_mesh(int type, uint id)
    {
        string? mesh = null;
        bodypart? found = find_bodypart(type, id);
        if (found != null)
        {
            mesh = found.get_mesh();
        }
        return mesh;
    }

    public StdList<string> animations = new();
    public StdList<string> preloads = new();
    public StdList<DetailSwitchTable> switchTables = new(() => new DetailSwitchTable());
    public StdMap<uint, bodypart>[] bodyparts = Arrays.New(4, () => new StdMap<uint, bodypart>(() => new bodypart()));
    public StdMap<uint, accessory> accessories = new(() => new accessory());
    public StdMap<uint, costume> costumes = new(() => new costume());
}
