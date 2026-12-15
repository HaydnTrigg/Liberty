using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Bases;

public static class Gameflow
{
    public static RoomId FindLocation(BaseId @base, string? nickname)
    {
        return BaseData.MakeLocationId(@base, nickname);
    }

    public static RoomId GetSpaceflightLocation()
    {
        return GameConstants.SpaceflightLocationId;
    }

    public static void GetBasePosition(SystemId system, BaseId @base, ref Vector position)
    {
        if (!@base.IsValid || !system.IsValid)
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
        CostumeDescriptions.Required.GetCostume(id, ref costume);
    }

    public static int GetBodyPart(string? name, CostumePart kind)
    {
        Bodypart? part = CostumeDescriptions.Required.FindBodypart(kind, name);
        if (part == null)
        {
            GameLog.Error($"Cannot find bodypart {name}");
            return 0;
        }
        return (int)part.Id;
    }

    public static int GetAccessory(string? name)
    {
        AccessoryDescription? part = CostumeDescriptions.Required.FindAccessory(name);
        if (part == null)
        {
            GameLog.Error($"Cannot find accessory {name}");
            return 0;
        }
        return (int)part.Id;
    }

    public static void GetCostumeSkeletonGender(in Costume costume, ref Gender gender)
    {
        gender = CostumeDescriptions.Required.GetCostumeGender(in costume);
    }

    public static uint CharacterCreate(CharacterDescription description)
    {
        CharacterProperties properties = new();
        properties.Initialize(description);
        return BaseDatabase.Get().AddCharacter(properties, description.Client);
    }

    public static void CharacterDestroy(ref uint character)
    {
        if (!NicknameId.IsNull(character))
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

    public static void MissionVendorAcceptance(uint mission, bool accepted, FormattedText text, ClientId client)
    {
        BaseDatabase.Get().MissionAcceptance(mission, accepted, text, client);
    }

    public static void ReportWhyMissionVendorEmpty(ClientId client, MissionVendorEmptyReason reason)
    {
        ServerModule.Current.Client.SendMissionVendorWhyEmpty(client, reason);
    }

    public static uint NewsBroadcastCreate(NewsBroadcastDescription description)
    {
        NewsBroadcastProperties properties = new();
        properties.Initialize(description);
        return BaseDatabase.Get().AddNews(properties, ClientId.All);
    }

    public static void NewsBroadcastDestroy(ref uint news)
    {
        if (news != unchecked((uint)-1))
        {
            BaseDatabase.Get().RemoveNews(news);
            news = unchecked((uint)-1);
        }
    }

    public static int GetCharacterPlacementCount(RoomId location)
    {
        BaseRoom? room = BaseDatabase.Get().GetRoom(location);
        return room != null ? room.GetPlacementCount() : 0;
    }

    public static bool GetCharacterPlacementByName(RoomId location, string? name, ref int index)
    {
        BaseRoom? room = BaseDatabase.Get().GetRoom(location);
        if (room == null)
        {
            return false;
        }

        index = room.FindPlacement(name);
        return index != -1;
    }

    public static string? GetCharacterPlacementName(RoomId location, int index)
    {
        CharacterPlacementInfo? placement = FindPlacement(location, index);
        return placement != null ? placement.Name : "";
    }

    public static void GetCharacterPlacementPosture(RoomId location, int index, ref Posture posture)
    {
        CharacterPlacementInfo? placement = FindPlacement(location, index);
        if (placement == null)
        {
            return;
        }

        posture = placement.Posture;
    }

    internal static CharacterPlacementInfo? FindPlacement(RoomId location, int index)
    {
        BaseRoom? room = BaseDatabase.Get().GetRoom(location);
        return room != null ? room.GetPlacement(index) : null;
    }

    internal static ServerBaseInfo? FindMarket(BaseId @base)
    {
        return @base.IsValid ? BaseDatabase.Get().GetBase(@base) : null;
    }
}
