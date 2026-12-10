
namespace Liberty.Game.Common;

public partial class ScriptBehavior : IClone<ScriptBehavior>
{
    public uint get_key()
    {
        return id;
    }

    public uint id = unchecked((uint)(-1));
    public uint room = 0;
    public bool placeEntities = true;
    public bool autoplay = false;
    public bool skippable = true;
    public uint relocateLocation = 0;
    public uint startRoom = 0;
    public bool bindCharacter = true;
    public uint[] characters = new uint[32];
    public string[] fixtures = Arrays.Text(32);
    public int numCharacters = 0;
    public string[] strings = Arrays.Text(32);
    public int[] stringTypes = new int[32];
    public int numStrings = 0;
    public int offerType = 0;
    public uint user = 0;
    public int responseType = 0;
    public FmtStr text1 = new();
    public FmtStr text2 = new();
    public uint rtc = 0;

    protected virtual void Destruct()
    {
        text2.Delete();
        text1.Delete();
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
        id = other.id;
        room = other.room;
        placeEntities = other.placeEntities;
        autoplay = other.autoplay;
        skippable = other.skippable;
        relocateLocation = other.relocateLocation;
        startRoom = other.startRoom;
        bindCharacter = other.bindCharacter;
        global::System.Array.Copy(other.characters, characters, characters.Length);
        global::System.Array.Copy(other.fixtures, fixtures, fixtures.Length);
        numCharacters = other.numCharacters;
        global::System.Array.Copy(other.strings, strings, strings.Length);
        global::System.Array.Copy(other.stringTypes, stringTypes, stringTypes.Length);
        numStrings = other.numStrings;
        offerType = other.offerType;
        user = other.user;
        responseType = other.responseType;
        text1.CopyFrom(other.text1);
        text2.CopyFrom(other.text2);
        rtc = other.rtc;
    }
}
