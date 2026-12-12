namespace Liberty.Game.Server.Bases;

public static class Gameflow
{
    public static uint FindLocation(uint @base, string? nickname)
    {
        return BaseData.MakeLocationId(@base, nickname);
    }

    public static uint GetSpaceflightLocation()
    {
        return GameConstants.SpaceflightLocationId.Id;
    }

    public static void GetBasePosition(uint system, uint @base, ref Vector position)
    {
        if ((@base & 0x3FFFFFFF) == 0 || (system & 0x3FFFFFFF) == 0)
        {
            return;
        }

        BasePosition lastPosition = ServerModule.Current._lastBasePosition;
        if (@base == lastPosition.Base)
        {
            position = lastPosition.Position;
            return;
        }

        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }

        int count = (int)universeSystem.GetObjectCount();
        for (int objectIndex = 0; objectIndex < count; objectIndex++)
        {
            Universe.StarSystem.SystemObject systemObject = new();
            if (universeSystem.GetObject(objectIndex, systemObject) && systemObject.DockWith == @base)
            {
                lastPosition.Base = @base;
                lastPosition.Position = systemObject.Position;
                position = systemObject.Position;
                return;
            }
        }
    }

    public static void GetCostumeById(int id, ref Costume costume)
    {
        CostumeDescriptions.Get().GetCostume(id, ref costume);
    }

    public static int GetBodyPart(string? name, int kind)
    {
        Bodypart? part = CostumeDescriptions.Get().FindBodypart(kind, name);
        if (part == null)
        {
            GameLog.Error($"Cannot find bodypart {name}");
            return 0;
        }
        return (int)part.Id;
    }

    public static int GetAccessory(string? name)
    {
        AccessoryDescription? part = CostumeDescriptions.Get().FindAccessory(name);
        if (part == null)
        {
            GameLog.Error($"Cannot find accessory {name}");
            return 0;
        }
        return (int)part.Id;
    }

    public static void GetCostumeSkeletonGender(in Costume costume, ref int gender)
    {
        gender = CostumeDescriptions.Get().GetCostumeGender(in costume);
    }

    public static uint CharacterCreate(CharacterDescription description)
    {
        CharacterProperties properties = new();
        properties.Initialize(description);
        return BaseDatabase.Get().AddCharacter(properties, description.Client);
    }

    public static void CharacterDestroy(ref uint character)
    {
        if ((character & 0x3FFFFFFF) != 0)
        {
            BaseDatabase.Get().RemoveCharacter(character);
            character = 0;
        }
    }

    public static void CharacterSetBehavior(uint character, uint behavior)
    {
        BaseDatabase.Get().SetCharacterBehavior(character, behavior);
    }

    public static uint CharacterBehaviorCreate(CharacterBehaviorDescription description)
    {
        ScriptBehavior behavior = new();
        behavior.Initialize(description);
        return BaseDatabase.Get().AddBehavior(behavior, description.Client);
    }

    public static void CharacterBehaviorDestroy(ref uint behavior)
    {
        if (behavior != unchecked((uint)-1))
        {
            BaseDatabase.Get().RemoveBehavior(behavior);
            behavior = unchecked((uint)-1);
        }
    }

    public static uint AmbientScriptCreate(AmbientScriptDescription description)
    {
        AmbientScriptProperties properties = new();
        properties.Initialize(description);
        return BaseDatabase.Get().AddAmbient(properties, description.Client);
    }

    public static void AmbientScriptDestroy(ref uint script)
    {
        if (script != unchecked((uint)-1))
        {
            BaseDatabase.Get().RemoveAmbient(script);
            script = unchecked((uint)-1);
        }
    }

    public static uint MissionVendorOfferCreate(MissionVendorOfferDescription description)
    {
        MissionVendorProperties properties = new();
        properties.Initialize(description);
        return BaseDatabase.Get().AddMission(properties, description.Client);
    }

    public static void MissionVendorOfferDestroy(ref uint offer)
    {
        if (offer != unchecked((uint)-1))
        {
            BaseDatabase.Get().RemoveMission(offer);
            offer = unchecked((uint)-1);
        }
    }

    public static void MissionVendorAcceptance(uint mission, bool accepted, FormattedText text, uint client)
    {
        BaseDatabase.Get().MissionAcceptance(mission, accepted, text, client);
    }

    public static void ReportWhyMissionVendorEmpty(uint client, MissionVendorEmptyReason reason)
    {
        ServerModule.Current._client.SendMissionVendorWhyEmpty(client, (uint)reason);
    }

    public static uint NewsBroadcastCreate(NewsBroadcastDescription description)
    {
        NewsBroadcastProperties properties = new();
        properties.Initialize(description);
        return BaseDatabase.Get().AddNews(properties, 0);
    }

    public static void NewsBroadcastDestroy(ref uint news)
    {
        if (news != unchecked((uint)-1))
        {
            BaseDatabase.Get().RemoveNews(news);
            news = unchecked((uint)-1);
        }
    }

    public static int GetCharacterPlacementCount(uint location)
    {
        BaseRoom? room = BaseDatabase.Get().GetRoom(location);
        return room != null ? room.GetPlacementCount() : 0;
    }

    public static bool GetCharacterPlacementByName(uint location, string? name, ref int index)
    {
        BaseRoom? room = BaseDatabase.Get().GetRoom(location);
        if (room == null)
        {
            return false;
        }

        index = room.FindPlacement(name);
        return index != -1;
    }

    public static string? GetCharacterPlacementName(uint location, int index)
    {
        CharacterPlacementInfo? placement = FindPlacement(location, index);
        return placement != null ? placement.Name : "";
    }

    public static void GetCharacterPlacementPosture(uint location, int index, ref uint posture)
    {
        CharacterPlacementInfo? placement = FindPlacement(location, index);
        if (placement == null)
        {
            return;
        }

        posture = (uint)placement.Posture;
    }

    internal static CharacterPlacementInfo? FindPlacement(uint location, int index)
    {
        BaseRoom? room = BaseDatabase.Get().GetRoom(location);
        return room != null ? room.GetPlacement(index) : null;
    }

    internal static ServerBaseInfo? FindMarket(uint @base)
    {
        return (@base & 0x3FFFFFFF) != 0 ? BaseDatabase.Get().GetBase(@base) : null;
    }
}
