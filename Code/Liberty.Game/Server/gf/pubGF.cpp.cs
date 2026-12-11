
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubGF_cpp;

public static partial class Pub
{
    public static partial class GF
    {
        public static uint FindLocation(uint @base, string? nickname)
        {
            return MakeLocationID(@base, nickname);
        }

        public static uint GetSpaceflightLocation()
        {
            return SpaceflightLocationID.id;
        }

        public static void GetBasePosition(uint system, uint @base, ref Vector position)
        {
            if ((@base & 0x3FFFFFFF) == 0 || (system & 0x3FFFFFFF) == 0)
            {
                return;
            }

            pubGF_cpp.BasePosition lastPosition = ServerModule.Current.lastPosition;
            if (@base == lastPosition.@base)
            {
                position = lastPosition.position;
                return;
            }

            Universe.ISystem? info = Universe.get_system(system);
            if (info == null)
            {
                return;
            }

            int count = (int)info.get_object_count();
            for (int i = 0; i < count; i++)
            {
                Universe.ISystem.Object @object = new();
                if (info.get_object(i, @object) && @object.dockWith == @base)
                {
                    lastPosition.@base = @base;
                    lastPosition.position = @object.position;
                    position = @object.position;
                    return;
                }
            }
        }

        public static void GetCostumeByID(int id, ref Costume costume)
        {
            GetCostumeDescriptions().get_costume(id, ref costume);
        }

        public static int GetBodyPart(string? name, int kind)
        {
            bodypart? part = GetCostumeDescriptions().find_bodypart(kind, name);
            if (part == null)
            {
                SERVER_ERROR("Server/gf/pubGF.cpp", 104, $"Cannot find bodypart {name}\n");
                return 0;
            }
            return (int)part.id;
        }

        public static int GetAccessory(string? name)
        {
            accessory? part = GetCostumeDescriptions().find_accessory(name);
            if (part == null)
            {
                SERVER_ERROR("Server/gf/pubGF.cpp", 115, $"Cannot find accessory {name}\n");
                return 0;
            }
            return (int)part.id;
        }

        public static void GetCostumeSkeletonGender(in Costume costume, ref int gender)
        {
            gender = GetCostumeDescriptions().get_costume_gender(in costume);
        }

        public static uint CharacterCreate(CharacterDescription description)
        {
            CharacterProperties properties = new();
            properties.init(description);
            return BaseDB.get().add_character(properties, description.client);
        }

        public static void CharacterDestroy(ref uint character)
        {
            if ((character & 0x3FFFFFFF) != 0)
            {
                BaseDB.get().remove_character(character);
                character = 0;
            }
        }

        public static void CharacterSetBehavior(uint character, uint behavior)
        {
            BaseDB.get().set_character_behavior(character, behavior);
        }

        public static uint CharacterBehaviorCreate(CharacterBehaviorDescription description)
        {
            ScriptBehavior behavior = new();
            behavior.init(description);
            return BaseDB.get().add_behavior(behavior, description.client);
        }

        public static void CharacterBehaviorDestroy(ref uint behavior)
        {
            if (behavior != unchecked((uint)-1))
            {
                BaseDB.get().remove_behavior(behavior);
                behavior = unchecked((uint)-1);
            }
        }

        public static uint AmbientScriptCreate(AmbientScriptDescription description)
        {
            AmbientScriptProperties properties = new();
            properties.init(description);
            return BaseDB.get().add_ambient(properties, description.client);
        }

        public static void AmbientScriptDestroy(ref uint script)
        {
            if (script != unchecked((uint)-1))
            {
                BaseDB.get().remove_ambient(script);
                script = unchecked((uint)-1);
            }
        }

        public static uint MissionVendorOfferCreate(MissionVendorOfferDescription description)
        {
            MissionVendorProperties properties = new();
            properties.init(description);
            return BaseDB.get().add_mission(properties, description.client);
        }

        public static void MissionVendorOfferDestroy(ref uint offer)
        {
            if (offer != unchecked((uint)-1))
            {
                BaseDB.get().remove_mission(offer);
                offer = unchecked((uint)-1);
            }
        }

        public static void MissionVendorAcceptance(uint mission, bool accepted, FmtStr text, uint client)
        {
            BaseDB.get().mission_acceptance(mission, accepted, text, client);
        }

        public static void ReportWhyMissionVendorEmpty(uint client, MVEmptyReason reason)
        {
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(client, (uint)reason);
        }

        public static uint NewsBroadcastCreate(NewsBroadcastDescription description)
        {
            NewsBroadcastProperties properties = new();
            properties.init(description);
            return BaseDB.get().add_news(properties, 0);
        }

        public static void NewsBroadcastDestroy(ref uint news)
        {
            if (news != unchecked((uint)-1))
            {
                BaseDB.get().remove_news(news);
                news = unchecked((uint)-1);
            }
        }

        public static int GetNumCharacterPlacements(uint location)
        {
            BaseRoom? room = BaseDB.get().get_room(location);
            return room != null ? room.get_placement_count() : 0;
        }

        public static bool GetCharacterPlacementByName(uint location, string? name, ref int index)
        {
            BaseRoom? room = BaseDB.get().get_room(location);
            if (room == null)
            {
                return false;
            }

            index = room.find_placement(name);
            return index != -1;
        }

        public static string? GetCharacterPlacementName(uint location, int index)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            return placement != null ? placement.name : "";
        }

        public static void GetCharacterPlacementPosture(uint location, int index, ref uint posture)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            if (placement == null)
            {
                return;
            }

            posture = (uint)placement.posture;
        }
    }
}

public static partial class Pub
{
    public static partial class Market
    {
        public static void GetMinInventory(uint @base, uint good, ref int minimum)
        {
            BaseInfo? info = (good & 0x3FFFFFFF) != 0 ? FindMarket(@base) : null;
            if (info == null)
            {
                return;
            }

            minimum = info.get_min_inventory(good);
        }

        public static void GetNumCommoditiesForSale(uint @base, ref int count)
        {
            count = 0;

            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return;
            }

            count = info.get_num_for_sale();
        }

        public static void GetCommoditiesForSale(uint @base, global::System.Span<uint> goods, ref int count)
        {
            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return;
            }

            info.get_for_sale(goods, ref count);
        }

        public static void GetNumCommoditiesInDemand(uint @base, ref int count)
        {
            count = 0;

            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return;
            }

            count = info.get_num_in_demand();
        }

        public static void GetCommoditiesInDemand(uint @base, global::System.Span<uint> goods, ref int count)
        {
            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return;
            }

            info.get_in_demand(goods, ref count);
        }
    }
}

public sealed partial class ServerModule
{
    internal readonly pubGF_cpp.BasePosition lastPosition = new();
}

internal static partial class pubGF_cpp
{
    public partial class BasePosition
    {
        public uint @base = 0;
        public Vector position = new Vector(0.0f, 0.0f, 0.0f);
    }

    internal static CharPlaceInfo? FindPlacement(uint location, int index)
    {
        BaseRoom? room = BaseDB.get().get_room(location);
        return room != null ? room.get_placement(index) : null;
    }

    internal static BaseInfo? FindMarket(uint @base)
    {
        return (@base & 0x3FFFFFFF) != 0 ? BaseDB.get().get_base(@base) : null;
    }
}
