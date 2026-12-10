
namespace Liberty.Game.Common;

public partial class CharacterDescription
{
    public CharacterDescription()
    {
        individualName = 0;
        affiliation = 0xFFFFFFFF;
        posture = null;
        behavior = -1;
        placementName = null;
        voice = 0;
        client = 0;
    }

    public uint location;
    public Costume costume = new();
    public int individualName;
    public uint affiliation;
    public string? posture;
    public int behavior;
    public string? placementName;
    public uint voice;
    public uint client;
}

public partial class CharacterBehaviorDescription
{
    public CharacterBehaviorDescription()
    {
        clear();
    }

    public void clear()
    {
        location = 0;
        placeEntities = true;
        autoplay = false;
        skippable = true;
        relocateLocation = 0;
        startRoom = 0;
        bindCharacter = true;
        numCharacters = 0;
        for (int i = 0; i < 32; i++)
        {
            strings[i] = null;
            stringTypes[i] = 0;
        }
        numStrings = 0;
        offerType = 0;
        user = 0;
        responseType = 0;
        text1.clear();
        text2.clear();
        rtc = 0;
        client = 0;
    }

    public void add_string(string? text, int type)
    {
        strings[numStrings] = text;
        stringTypes[numStrings++] = type;
    }

    public uint location;
    public bool placeEntities;
    public bool autoplay;
    public bool skippable;
    public int relocateLocation;
    public uint startRoom;
    public bool bindCharacter;
    public uint[] characters = new uint[32];
    public string?[] fixtures = new string?[32];
    public int numCharacters;
    public string?[] strings = new string?[32];
    public int[] stringTypes = new int[32];
    public int numStrings;
    public int offerType;
    public uint user;
    public int responseType;
    public FmtStr text1 = new();
    public FmtStr text2 = new();
    public uint rtc;
    public uint client;

    protected virtual void Destruct()
    {
        text2.Delete();
        text1.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MissionVendorOfferDescription
{
    public MissionVendorOfferDescription()
    {
        clear();
    }

    public void clear()
    {
        @base = 0;
        offerID = 0;
        responseType = 0;
        type = 0;
        text0.clear();
        text1.clear();
        text2.clear();
        reward = 0;
        client = 0;
    }

    public uint @base;
    public uint offerID;
    public uint responseType;
    public int type;
    public FmtStr text0 = new();
    public FmtStr text1 = new();
    public FmtStr text2 = new();
    public uint reward;
    public uint client;

    protected virtual void Destruct()
    {
        text2.Delete();
        text1.Delete();
        text0.Delete();
    }

    public void Delete() => Destruct();
}

public partial class NewsBroadcastDescription
{
    public NewsBroadcastDescription()
    {
        clear();
    }

    public void clear()
    {
        @base = 0;
        breaking = false;
        autoselect = false;
        icon = 0;
        category.clear();
        headline.clear();
        text.clear();
        logo = null;
        audio = null;
        client = 0;
    }

    public uint @base;
    public bool breaking;
    public bool autoselect;
    public int icon;
    public FmtStr category = new();
    public FmtStr headline = new();
    public FmtStr text = new();
    public string? logo;
    public string? audio;
    public uint client;

    protected virtual void Destruct()
    {
        text.Delete();
        headline.Delete();
        category.Delete();
    }

    public void Delete() => Destruct();
}

public partial class AmbientScriptDescription
{
    public AmbientScriptDescription()
    {
        type = 1;
        client = 0;
    }

    public uint room;
    public uint type;
    public bool loop;
    public string? name;
    public uint client;
}
