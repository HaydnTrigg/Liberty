using System;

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
        loop = false;
        name = description.name != null ? description.name : "";
    }
}

public static partial class Globals
{
    public static void ParseGUID(string? text, ref Guid guid)
    {
        int brace = text!.IndexOf('{');
        guid = Guid.TryParse(brace < 0 ? text : text[brace..], out Guid parsed) ? parsed : default;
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
        return LeadingNumber.Real(StringIndex(text, index));
    }
}
