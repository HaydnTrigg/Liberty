using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content.Bases;

public class Character
{
    public const uint NoBehavior = unchecked((uint)-1);

    public Character()
    {
        References = 1;
        Behavior = NoBehavior;
        Handle = 0;
        Location = RoomId.None;
        Affiliation = ReputationGroupId.None;
        Placement = -1;
        Client = ClientId.None;
        Gender = Gender.None;
        Voice = 0;
        TalkCount = 0;
    }

    public int References;
    public uint Behavior;
    public uint Handle;
    public RoomId Location;
    public ReputationGroupId Affiliation;
    public int Placement;
    public string Fixture { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";
    public ClientId Client;
    public Gender Gender;
    public uint Voice;
    public IdString Nickname = new();
    public int TalkCount;
    public Offer Offer = new();

    public Character Clone()
    {
        Character copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(Character other)
    {
        References = other.References;
        Behavior = other.Behavior;
        Handle = other.Handle;
        Location = other.Location;
        Affiliation = other.Affiliation;
        Placement = other.Placement;
        Fixture = other.Fixture;
        Client = other.Client;
        Gender = other.Gender;
        Voice = other.Voice;
        Nickname = other.Nickname;
        TalkCount = other.TalkCount;
        Offer.CopyFrom(other.Offer);
    }

    protected virtual void Destruct()
    {
        Offer.Delete();
    }

    public void Delete() => Destruct();

    public void SetBehavior(uint newBehavior)
    {
        if (Behavior != NoBehavior)
        {
            Gameflow.CharacterBehaviorDestroy(ref Behavior);
        }
        Gameflow.CharacterSetBehavior(Handle, newBehavior);
        Behavior = newBehavior;
    }

    public void Create(CharacterInfo info)
    {
        CharacterDescription description = new();
        description.Location = info.Location;
        description.Costume = info.Costume;
        Gameflow.GetCostumeSkeletonGender(in info.Costume, ref Gender);
        description.IndividualName = info.IndividualName;
        description.Affiliation = info.Affiliation;
        if (info.Posture.Length == 0)
        {
            Posture posture = Posture.Stand;
            Gameflow.GetCharacterPlacementPosture(info.Location, info.Placement, ref posture);
            description.Posture = GenericScripts.GetPosture(Gender, posture);
        }
        else
        {
            description.Posture = info.Posture;
        }
        description.Behavior = -1;
        description.PlacementName = info.Placement != -1 ? Gameflow.GetCharacterPlacementName(info.Location, info.Placement) : null;
        description.Voice = info.Voice;
        description.Client = info.Client;

        Handle = Gameflow.CharacterCreate(description);
        Client = info.Client;
        Affiliation = info.Affiliation;
        Location = info.Location;
        Placement = info.Placement;
        Fixture = info.Fixture;
        Nickname = info.Nickname;
        Voice = info.Voice;
    }

    public void AddTalk()
    {
        TalkCount++;
    }

    public void SetOffer(Offer newOffer)
    {
        Offer.CopyFrom(newOffer);
    }
}
