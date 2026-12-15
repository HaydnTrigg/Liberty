namespace Liberty.Game.Common;

public class ScriptBehavior
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = unchecked((uint)(-1));

    public RoomId Room;

    public bool PlaceEntities = true;

    public bool Autoplay = false;

    public bool Skippable = true;

    public RoomId RelocateLocation;
    public RoomId StartRoom;

    public bool BindCharacter = true;

    public uint[] Characters = new uint[CharacterBehaviorDescription.MaxCharacters];
    public string[] Fixtures = Arrays.Text(32);
    public int CharacterCount = 0;

    public string[] ScriptLines = Arrays.Text(32);
    public SequenceScriptType[] ScriptLineTypes = new SequenceScriptType[CharacterBehaviorDescription.MaxStrings];
    public int ScriptLineCount = 0;

    public BehaviorOfferKind OfferKind = BehaviorOfferKind.Blowoff;
    public uint User = 0;

    public OfferResponseType ResponseType = OfferResponseType.None;
    public FormattedText OfferText = new();
    public FormattedText OfferInformation = new();

    public uint Rtc = 0;

    protected virtual void Destruct()
    {
        OfferInformation.Delete();
        OfferText.Delete();
    }

    public void Delete() => Destruct();

    public ScriptBehavior Clone()
    {
        ScriptBehavior copy = new ScriptBehavior();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ScriptBehavior other)
    {
        Id = other.Id;
        Room = other.Room;
        PlaceEntities = other.PlaceEntities;
        Autoplay = other.Autoplay;
        Skippable = other.Skippable;
        RelocateLocation = other.RelocateLocation;
        StartRoom = other.StartRoom;
        BindCharacter = other.BindCharacter;
        global::System.Array.Copy(other.Characters, Characters, Characters.Length);
        global::System.Array.Copy(other.Fixtures, Fixtures, Fixtures.Length);
        CharacterCount = other.CharacterCount;
        global::System.Array.Copy(other.ScriptLines, ScriptLines, ScriptLines.Length);
        global::System.Array.Copy(other.ScriptLineTypes, ScriptLineTypes, ScriptLineTypes.Length);
        ScriptLineCount = other.ScriptLineCount;
        OfferKind = other.OfferKind;
        User = other.User;
        ResponseType = other.ResponseType;
        OfferText.CopyFrom(other.OfferText);
        OfferInformation.CopyFrom(other.OfferInformation);
        Rtc = other.Rtc;
    }

    public void Initialize(CharacterBehaviorDescription description)
    {
        Id = unchecked((uint)(-1));
        Room = description.Location;
        PlaceEntities = description.PlaceEntities;
        Autoplay = description.Autoplay;
        Skippable = description.Skippable;
        RelocateLocation = description.RelocateLocation;
        StartRoom = description.StartRoom;
        BindCharacter = description.BindCharacter;
        CharacterCount = global::System.Math.Min(description.CharacterCount, 32);
        for (int characterIndex = 0; characterIndex < CharacterCount; characterIndex++)
        {
            Characters[characterIndex] = description.Characters[characterIndex];
            Fixtures[characterIndex] = description.Fixtures[characterIndex] ?? "";
        }
        ScriptLineCount = global::System.Math.Min(description.StringCount, 32);
        for (int stringIndex = 0; stringIndex < ScriptLineCount; stringIndex++)
        {
            ScriptLines[stringIndex] = description.Strings[stringIndex] ?? "";
            ScriptLineTypes[stringIndex] = description.StringTypes[stringIndex];
        }
        OfferKind = description.OfferKind;
        User = description.User;
        ResponseType = description.ResponseType;
        OfferText.CopyFrom(description.OfferText);
        OfferInformation.CopyFrom(description.OfferInformation);
        Rtc = description.Rtc;
    }
}
