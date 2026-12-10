
namespace Liberty.Game.Common;
using static Liberty.Game.Common.ScriptBehavior_cpp;

public partial class CharacterProperties
{
    public void init(CharacterDescription description)
    {
        id = 0;
        client = 0;
        room = description.location;
        individualName = (uint)description.individualName;
        affiliation = (int)description.affiliation;
        name = "";
        placement = description.placementName != null ? description.placementName : "";
        occupancy = 0;
        posture = 0;
        costume = description.costume;
        script = description.posture != null ? description.posture : "";
        behavior = description.behavior;
        voice = description.voice;
    }
}

public partial class ScriptBehavior
{
    public void init(CharacterBehaviorDescription description)
    {
        id = unchecked((uint)(-1));
        room = description.location;
        placeEntities = description.placeEntities;
        autoplay = description.autoplay;
        skippable = description.skippable;
        relocateLocation = (uint)description.relocateLocation;
        startRoom = description.startRoom;
        bindCharacter = description.bindCharacter;
        numCharacters = global::System.Math.Min(description.numCharacters, 32);
        for (int i = 0; i < numCharacters; i++)
        {
            characters[i] = description.characters[i];
            fixtures[i] = description.fixtures[i] != null ? description.fixtures[i]! : "";
        }
        numStrings = global::System.Math.Min(description.numStrings, 32);
        for (int i = 0; i < numStrings; i++)
        {
            strings[i] = description.strings[i] != null ? description.strings[i]! : "";
            stringTypes[i] = description.stringTypes[i];
        }
        offerType = description.offerType;
        user = description.user;
        responseType = description.responseType;
        text1.CopyFrom(description.text1);
        text2.CopyFrom(description.text2);
        rtc = description.rtc;
    }
}

internal static partial class ScriptBehavior_cpp
{
}
