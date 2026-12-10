using static Liberty.Game.Common.Parse_cpp;

namespace Liberty.Game.Common;

public partial class MissionVendorProperties
{
    public void init(MissionVendorOfferDescription description)
    {
        id = unchecked((uint)(-1));
        @base = description.@base;
        offerID = description.offerID;
        responseType = description.responseType;
        type = description.type;
        text0.CopyFrom(description.text0);
        text1.CopyFrom(description.text1);
        text2.CopyFrom(description.text2);
        reward = description.reward;
    }

    public string? get_icon_texture()
    {
        switch (type)
        {
            case 1:
                return "MIS_destroy";
            case 2:
                return "MIS_destroyinstallation";
            case 3:
                return "MIS_assassinate";
            case 4:
                return "MIS_destroycontraband";
            case 5:
                return "MIS_bountyoffer";
            case 6:
                return "MIS_retrievemissingitem";
            default:
                return null;
        }
    }
}

public partial class NewsBroadcastProperties
{
    public void init(NewsBroadcastDescription description)
    {
        id = unchecked((uint)(-1));
        @base = description.@base;
        breaking = description.breaking;
        autoselect = description.autoselect;
        icon = description.icon;
        category.CopyFrom(description.category);
        headline.CopyFrom(description.headline);
        text.CopyFrom(description.text);
        logo = description.logo != null ? description.logo : "";
        audio = CreateID(description.audio);
    }

    public string? get_logo_texture()
    {
        return logo.Length != 0 ? logo : "genericnews";
    }
}

public partial class AmbientScriptProperties
{
    public void init(AmbientScriptDescription description)
    {
        id = 0;
        room = description.room;
        type = description.type;
        loop = description.loop;
        name = description.name != null ? description.name : "";
    }
}

public static partial class Globals
{
    internal const string ParseGUID_NULL_GUID = "{00000000-0000-0000-0000-000000000000}";

    public static global::System.Guid? ParseGUID(string? text, ref global::System.Guid guid)
    {
        int p = 0;
        while (CRuntime.CharAt(text!, p) != '\0' && CRuntime.CharAt(text!, p) != '{')
        {
            p++;
        }
        if (CRuntime.StrCmp(text, ParseGUID_NULL_GUID, ParseGUID_NULL_GUID.Length) == 0)
        {
            guid = default;
            return null;
        }
        skip_separator(text!, ref p);

        uint data1 = read_hex_field(text!, ref p);
        uint data2 = read_hex_field(text!, ref p);
        uint data3 = read_hex_field(text!, ref p);
        global::System.Span<byte> data4 = stackalloc byte[8];
        data4[0] = read_hex_byte(text!, ref p);
        data4[1] = read_hex_byte(text!, ref p);
        skip_separator(text!, ref p);
        for (int i = 2; i < 8; i++)
        {
            data4[i] = read_hex_byte(text!, ref p);
        }

        guid = new global::System.Guid(data1, (ushort)data2, (ushort)data3, data4[0], data4[1], data4[2], data4[3], data4[4], data4[5], data4[6], data4[7]);
        return guid == global::System.Guid.Empty ? null : guid;
    }

    public static double ParseNumber(string? text)
    {
        return global::Liberty.Files.Ini.IniReader.ParseNumber(text!);
    }

    public static string? StringIndex(string? text, uint index)
    {
        return global::Liberty.Files.Ini.IniReader.StringIndex(text!, index);
    }

    public static double ValueNum(string? text, uint index)
    {
        return CRuntime.atof(StringIndex(text, index));
    }
}

internal static partial class Parse_cpp
{
    internal static bool is_hex_digit(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
    }

    internal static void skip_separator(string text, ref int p)
    {
        if (CRuntime.CharAt(text, p) != '\0')
        {
            p++;
        }
    }

    internal static uint read_hex_field(string text, ref int p)
    {
        int start = p;
        while (CRuntime.CharAt(text, p) != '\0' && is_hex_digit(CRuntime.CharAt(text, p)))
        {
            p++;
        }
        skip_separator(text, ref p);
        return CRuntime.strtoul(text.Substring(start), 16);
    }

    internal static byte read_hex_byte(string text, ref int p)
    {
        string hex = "";
        for (int i = 0; i < 2 && CRuntime.CharAt(text, p) != '\0'; i++)
        {
            hex += text[p++];
        }
        return (byte)CRuntime.strtoul(hex, 16);
    }
}
