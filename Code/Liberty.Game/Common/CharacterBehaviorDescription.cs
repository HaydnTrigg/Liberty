namespace Liberty.Game.Common;

public class CharacterBehaviorDescription
{
    public const int MaxStrings = 32;

    public const int MaxCharacters = 32;

    public CharacterBehaviorDescription()
    {
        Clear();
    }

    public void Clear()
    {
        Location = RoomId.None;
        PlaceEntities = true;
        Autoplay = false;
        Skippable = true;
        RelocateLocation = RoomId.None;
        StartRoom = RoomId.None;
        BindCharacter = true;
        CharacterCount = 0;
        for (int stringIndex = 0; stringIndex < MaxStrings; stringIndex++)
        {
            Strings[stringIndex] = null;
            StringTypes[stringIndex] = SequenceScriptType.Next;
        }
        StringCount = 0;
        OfferKind = BehaviorOfferKind.Blowoff;
        User = 0;
        ResponseType = OfferResponseType.None;
        OfferText.Clear();
        OfferInformation.Clear();
        Rtc = 0;
        Client = ClientId.All;
    }

    public void AddString(string? text, SequenceScriptType type)
    {
        Strings[StringCount] = text;
        StringTypes[StringCount++] = type;
    }

    public RoomId Location;
    public bool PlaceEntities;
    public bool Autoplay;
    public bool Skippable;
    public RoomId RelocateLocation;
    public RoomId StartRoom;
    public bool BindCharacter;
    public uint[] Characters = new uint[MaxCharacters];
    public string?[] Fixtures = new string?[MaxCharacters];
    public int CharacterCount;
    public string?[] Strings = new string?[MaxStrings];
    public SequenceScriptType[] StringTypes = new SequenceScriptType[MaxStrings];
    public int StringCount;
    public BehaviorOfferKind OfferKind;
    public uint User;
    public OfferResponseType ResponseType;
    public FormattedText OfferText = new();
    public FormattedText OfferInformation = new();
    public uint Rtc;
    public ClientId Client;
}
