using System;

namespace Liberty.Game.Common;

public class CostumeDescription
{
    public const int PartCount = 4;

    public uint Id;
    public Gender Gender;

    public Bodypart?[] Parts = new Bodypart?[PartCount];
    public Bodypart? Body { get => Parts[(int)CostumePart.Body]; set => Parts[(int)CostumePart.Body] = value; }
    public Bodypart? Head { get => Parts[(int)CostumePart.Head]; set => Parts[(int)CostumePart.Head] = value; }
    public Bodypart? LeftHand { get => Parts[(int)CostumePart.LeftHand]; set => Parts[(int)CostumePart.LeftHand] = value; }
    public Bodypart? RightHand { get => Parts[(int)CostumePart.RightHand]; set => Parts[(int)CostumePart.RightHand] = value; }
    public AccessoryDescription Accessory(int index)
    {
        return Accessories[index] ?? throw new InvalidOperationException("The costume has no accessory at the index.");
    }

    public AccessoryDescription?[] Accessories = new AccessoryDescription?[Costume.MaxAccessories];
    public int AccessoryCount;

    public CostumeDescription()
    {
        Id = 0;
        Gender = Gender.None;
        Parts = new Bodypart?[PartCount];
        AccessoryCount = 0;
    }

    public void SetPart(CostumePart type, Bodypart part)
    {
        Parts[(int)type] = part;
        CostumeDescriptions.AdjustGender(ref Gender, part.GetGender());
    }
}
