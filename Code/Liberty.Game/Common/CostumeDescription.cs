namespace Liberty.Game.Common;

public class CostumeDescription
{
    public uint Id;
    public int Gender;

    public Bodypart?[] Parts = new Bodypart?[4];
    public Bodypart? Body { get => Parts[0]; set => Parts[0] = value; }
    public Bodypart? Head { get => Parts[1]; set => Parts[1] = value; }
    public Bodypart? LeftHand { get => Parts[2]; set => Parts[2] = value; }
    public Bodypart? RightHand { get => Parts[3]; set => Parts[3] = value; }
    public AccessoryDescription?[] Accessories = new AccessoryDescription?[8];
    public int AccessoryCount;

    public CostumeDescription()
    {
        Id = 0;
        Gender = 0;
        Parts = new Bodypart?[4];
        AccessoryCount = 0;
    }

    public void SetPart(int type, Bodypart? part)
    {
        Parts[type] = part;
        CostumeDescriptions.AdjustGender(ref Gender, part.GetGender());
    }
}
