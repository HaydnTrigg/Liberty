
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubGF_cpp;

public static partial class Pub
{
    public static partial class GF
    {
        public static uint FindBase(string? nickname)
        {
            return CreateID(nickname);
        }

        public static uint FindLocation(uint @base, string? nickname)
        {
            return MakeLocationID(@base, nickname);
        }

        public static uint GetSpaceflightLocation()
        {
            return SpaceflightLocationID.id;
        }

        public static int GetBasePosition(uint system, uint @base, ref Vector position)
        {
            if ((@base & 0x3FFFFFFF) == 0 || (system & 0x3FFFFFFF) == 0)
            {
                return -2;
            }

            if (@base == lastPosition.@base)
            {
                position = lastPosition.position;
                return 0;
            }

            Universe.ISystem? info = Universe.get_system(system);
            if (info == null)
            {
                return -2;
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
                    return 0;
                }
            }
            return -2;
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
                SERVER_ERROR("Server/gf/pubGF.cpp", 104, "Cannot find bodypart %s\n", name);
                return 0;
            }
            return (int)part.id;
        }

        public static int GetAccessory(string? name)
        {
            accessory? part = GetCostumeDescriptions().find_accessory(name);
            if (part == null)
            {
                SERVER_ERROR("Server/gf/pubGF.cpp", 115, "Cannot find accessory %s\n", name);
                return 0;
            }
            return (int)part.id;
        }

        public static int GetCostumeSkeletonGender(in Costume costume, ref int gender)
        {
            gender = GetCostumeDescriptions().get_costume_gender(in costume);
            return 0;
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

        public static int GetMissionVendorOfferCount(uint @base, uint client)
        {
            return BaseDB.get().get_mission_count(@base, client);
        }

        public static void MissionVendorAcceptance(uint mission, bool accepted, FmtStr text, uint client)
        {
            BaseDB.get().mission_acceptance(mission, accepted, text, client);
        }

        public static int ReportWhyMissionVendorEmpty(uint client, MVEmptyReason reason)
        {
            pClient.Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(client, (uint)reason);
            return 0;
        }

        public static uint NewsBroadcastCreate(NewsBroadcastDescription description)
        {
            NewsBroadcastProperties properties = new();
            properties.init(description);
            return BaseDB.get().add_news(properties, description.client);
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

        public static int GetCharacterPlacementByName(uint location, string? name, ref int index)
        {
            BaseRoom? room = BaseDB.get().get_room(location);
            if (room == null)
            {
                return -2;
            }

            index = room.find_placement(name);
            return index != -1 ? 0 : -3;
        }

        public static string? GetCharacterPlacementName(uint location, int index)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            return placement != null ? placement.name : "";
        }

        public static uint GetCharacterPlacementOccupancy(uint location, int index)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            return placement != null ? placement.occupancy : 0;
        }

        public static int GetCharacterPlacementPosture(uint location, int index, ref uint posture)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            if (placement == null)
            {
                return -2;
            }

            posture = (uint)placement.posture;
            return 0;
        }

        public static bool GetCharacterPlacementProperties(uint location, int index, SetpointProperties? properties)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            if (placement == null || placement.name == null)
            {
                return false;
            }

            properties.extract_from_name(placement.name);
            return properties.valid;
        }

        public static bool IsCharacterPlacementNormal(uint location, int index)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            return (placement != null ? placement.type : 0) == 0;
        }

        public static bool IsCharacterPlacementSpecial(uint location, int index)
        {
            CharPlaceInfo? placement = FindPlacement(location, index);
            return (placement != null ? placement.type : 0) == 1;
        }

        public static uint GetCharacterOnPlacement(uint location, uint client, int index)
        {
            BaseRoom? room = BaseDB.get().get_room(location);
            return room != null ? room.get_character_on_placement(client, index) : 0;
        }

        public static string? FormCharacterPlacementName(SetpointProperties? properties)
        {
            return properties.combine_to_name();
        }

        public static void EnumerateCharacterPlacementIni(uint location, global::System.Action<int, INI_Reader?, object?>? callback, object? context)
        {
            BaseRoom? room = BaseDB.get().get_room(location);
            if (room != null)
            {
                room.enumerate_placements(callback, context);
            }
        }

        public static float GetRtcPerformanceSlider()
        {
            return IsMPServer() ? 1.0f : RtcSlider.get_slider();
        }
    }
}

public static partial class Pub
{
    public static partial class Market
    {
        public static int GetMinInventory(uint @base, uint good, ref int minimum)
        {
            BaseInfo? info = (good & 0x3FFFFFFF) != 0 ? FindMarket(@base) : null;
            if (info == null)
            {
                return -4;
            }

            minimum = info.get_min_inventory(good);
            return 0;
        }

        public static int GetPrice(uint @base, uint good, ref float price)
        {
            BaseInfo? info = (good & 0x3FFFFFFF) != 0 ? FindMarket(@base) : null;
            if (info == null)
            {
                return -4;
            }

            price = info.get_price(good);
            return 0;
        }

        public static int GetNominalPrice(uint good, ref float price)
        {
            GoodInfo? info = (good & 0x3FFFFFFF) != 0 ? GoodList.find_by_id(good) : null;
            if (info == null)
            {
                return -4;
            }

            price = info.price;
            return 0;
        }

        public static int GetGoodJumpDist(uint good, ref uint distance)
        {
            GoodInfo? info = GoodList.find_by_id(good);
            if (info == null)
            {
                return -4;
            }

            distance = (uint)info.jumpDist;
            return 0;
        }

        public static int IsGoodInDemand(uint @base, uint good, ref bool in_demand)
        {
            in_demand = false;

            BaseInfo? info = (good & 0x3FFFFFFF) != 0 ? FindMarket(@base) : null;
            if (info == null)
            {
                return -4;
            }

            in_demand = info.is_in_demand(good);
            return 0;
        }

        public static int GetNumCommoditiesForSale(uint @base, ref int count)
        {
            count = 0;

            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return -4;
            }

            count = info.get_num_for_sale();
            return 0;
        }

        public static int GetCommoditiesForSale(uint @base, global::System.Span<uint> goods, ref int count)
        {
            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return -4;
            }

            info.get_for_sale(goods, ref count);
            return 0;
        }

        public static int GetNumCommoditiesInDemand(uint @base, ref int count)
        {
            count = 0;

            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return -4;
            }

            count = info.get_num_in_demand();
            return 0;
        }

        public static int GetCommoditiesInDemand(uint @base, global::System.Span<uint> goods, ref int count)
        {
            BaseInfo? info = FindMarket(@base);
            if (info == null)
            {
                return -4;
            }

            info.get_in_demand(goods, ref count);
            return 0;
        }
    }
}

internal static partial class pubGF_cpp
{
    public partial class BasePosition
    {
        public uint @base = 0;
        public Vector position = new Vector(0.0f, 0.0f, 0.0f);
    }

    internal static BasePosition lastPosition = new();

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
