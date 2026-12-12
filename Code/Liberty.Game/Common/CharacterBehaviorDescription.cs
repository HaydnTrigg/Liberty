namespace Liberty.Game.Common;

public class CharacterBehaviorDescription
{
    public CharacterBehaviorDescription()
    {
        Clear();
    }

    public void Clear()
    {
        Location = 0;
        PlaceEntities = true;
        Autoplay = false;
        Skippable = true;
        RelocateLocation = 0;
        StartRoom = 0;
        BindCharacter = true;
        CharacterCount = 0;
        for (int stringIndex = 0; stringIndex < 32; stringIndex++)
        {
            Strings[stringIndex] = null;
            StringTypes[stringIndex] = 0;
        }
        StringCount = 0;
        OfferType = 0;
        User = 0;
        ResponseType = 0;
        OfferText.Clear();
        OfferInformation.Clear();
        Rtc = 0;
        Client = 0;
    }

    public void AddString(string? text, int type)
    {
        Strings[StringCount] = text;
        StringTypes[StringCount++] = type;
    }

    public uint Location;
    public bool PlaceEntities;
    public bool Autoplay;
    public bool Skippable;
    public int RelocateLocation;
    public uint StartRoom;
    public bool BindCharacter;
    public uint[] Characters = new uint[32];
    public string?[] Fixtures = new string?[32];
    public int CharacterCount;
    public string?[] Strings = new string?[32];
    public int[] StringTypes = new int[32];
    public int StringCount;
    public int OfferType;
    public uint User;
    public int ResponseType;
    public FormattedText OfferText = new();
    public FormattedText OfferInformation = new();
    public uint Rtc;
    public uint Client;
}
