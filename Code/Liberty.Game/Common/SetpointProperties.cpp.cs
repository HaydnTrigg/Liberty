
namespace Liberty.Game.Common;
using static Liberty.Game.Common.SetpointProperties_cpp;

public partial class SetpointProperties
{
    public SetpointProperties()
    {
        clear();
    }

    public void clear()
    {
        valid = false;
        special = false;
        occupancy = -1;
        role = "";
        zone = -1;
        segment = "";
        posture = -1;
    }

    public void set_segment(string? text)
    {
        segment = Text.Fit(text, 16 - 1);
        int length = segment.Length;
        char[] chars = segment.ToCharArray();
        for (int i = 0; i < length; i++)
        {
            chars[i] = (char)CRuntime.toupper((int)(byte)chars[i]);
        }
        segment = new string(chars);
    }

    public void extract_from_name(string? name)
    {
        string? copy = null;
        malloc_strcpy(ref copy, name);
        int length = copy.Length;
        char[] chars = copy.ToCharArray();
        for (int i = 0; i < length; i++)
        {
            chars[i] = (char)CRuntime.tolower((int)(byte)chars[i]);
        }
        copy = new string(chars);

        string? prefix = CRuntime.strtok(copy, "/");
        string? occupancy_part = CRuntime.strtok(null, "/");
        string? part = CRuntime.strtok(null, "/");
        string? number = CRuntime.strtok(null, "/");
        string? segment_part = CRuntime.strtok(null, "/");
        string? posture_part = CRuntime.strtok(null, "/");

        if (prefix == null || (string.CompareOrdinal(prefix, "zs") != 0 && string.CompareOrdinal(prefix, "zg") != 0))
        {
            valid = false;
            malloc_strfree(ref copy);
            return;
        }
        if (posture_part == null)
        {
            posture_part = "";
        }
        if (occupancy_part == null || part == null || number == null || segment_part == null)
        {
            COMMON_ERROR("Common/SetpointProperties.cpp", 79, "setpoint name %s does not match naming convention\n", name);
            valid = false;
            malloc_strfree(ref copy);
            return;
        }
        valid = true;

        special = string.CompareOrdinal(prefix, "zs") == 0;

        if (string.CompareOrdinal(occupancy_part, "pc") == 0)
        {
            occupancy = 1;
        }
        else if (string.CompareOrdinal(occupancy_part, "npc") == 0)
        {
            occupancy = 0;
        }
        else if (string.CompareOrdinal(occupancy_part, "none") == 0)
        {
            occupancy = -1;
        }
        else if (string.CompareOrdinal(occupancy_part, "rpc") == 0)
        {
            occupancy = 2;
        }
        else
        {
            COMMON_ERROR("Common/SetpointProperties.cpp", 106, "setpoint character type %s (of %s) is not pc, npc, none, or rpc\n", occupancy_part, name);
        }

        role = part;
        int end = 0;
        zone = CRuntime.strtol(number, out end, 10);
        if (CRuntime.CharAt(number, end) != '\0')
        {
            COMMON_ERROR("Common/SetpointProperties.cpp", 114, "setpoint zone number %s (of %s) is not a number\n", number, name);
        }
        set_segment(segment_part);

        if (string.CompareOrdinal(posture_part, "stand") == 0)
        {
            posture = 0;
        }
        else if (string.CompareOrdinal(posture_part, "sitlow") == 0)
        {
            posture = 1;
        }
        else if (string.CompareOrdinal(posture_part, "sithigh") == 0)
        {
            posture = 2;
        }
        else
        {
            if (!special)
            {
                COMMON_ERROR("Common/SetpointProperties.cpp", 135, "invalid posture %s in setpoint marker %s - if this is a special relocation marker, mark it with Zs\n",
                    posture_part, name);
            }
            posture = 3;
        }
        malloc_strfree(ref copy);
    }

    private static string combine_to_name_buffer = "";

    public string? combine_to_name()
    {
        if (!valid)
        {
            return null;
        }

        combine_to_name_buffer = Text.Fit(special ? "Zs/" : "Zg/", 0x400 - 1);

        switch (occupancy)
        {
            case 1:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "pc/", 0x400 - 1);
                break;
            case 2:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "rpc/", 0x400 - 1);
                break;
            case 0:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "npc/", 0x400 - 1);
                break;
            default:
                COMMON_ERROR("Common/SetpointProperties.cpp", 166, "%s", "Invalid occupancy value for setpoint\n");
                break;
        }

        string number = "";
        combine_to_name_buffer = Text.Fit(combine_to_name_buffer + role, 0x400 - 1);
        combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "/", 0x400 - 1);
        number = Text.Fit(CFormat.Sprintf("%02d/", zone), 64 - 1);
        combine_to_name_buffer = Text.Fit(combine_to_name_buffer + number, 0x400 - 1);
        combine_to_name_buffer = Text.Fit(combine_to_name_buffer + segment, 0x400 - 1);
        combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "/", 0x400 - 1);

        switch (posture)
        {
            case 0:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "stand", 0x400 - 1);
                break;
            case 1:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "sitlow", 0x400 - 1);
                break;
            case 2:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "sithigh", 0x400 - 1);
                break;
            case 3:
                combine_to_name_buffer = Text.Fit(combine_to_name_buffer + "special", 0x400 - 1);
                break;
            default:
                COMMON_ERROR("Common/SetpointProperties.cpp", 193, "%s", "Invalid posture value for setpoint\n");
                break;
        }
        return combine_to_name_buffer;
    }
}

internal static partial class SetpointProperties_cpp
{
}
