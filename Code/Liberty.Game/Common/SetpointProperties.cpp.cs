using System;
using System.Globalization;
using System.Text;

namespace Liberty.Game.Common;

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
        segment = (text!.Length > 15 ? text[..15] : text).ToUpperInvariant();
    }

    public void extract_from_name(string? name)
    {
        string[] parts = name!.ToLowerInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? Part(int index) => index < parts.Length ? parts[index] : null;
        string? prefix = Part(0);
        string? occupancy_part = Part(1);
        string? part = Part(2);
        string? number = Part(3);
        string? segment_part = Part(4);
        string posture_part = Part(5) ?? "";

        if (prefix is not ("zs" or "zg"))
        {
            valid = false;
            return;
        }
        if (occupancy_part == null || part == null || number == null || segment_part == null)
        {
            COMMON_ERROR("Common/SetpointProperties.cpp", 79, $"setpoint name {name} does not match naming convention\n");
            valid = false;
            return;
        }
        valid = true;

        special = prefix == "zs";

        switch (occupancy_part)
        {
            case "pc":
                occupancy = 1;
                break;
            case "npc":
                occupancy = 0;
                break;
            case "none":
                occupancy = -1;
                break;
            case "rpc":
                occupancy = 2;
                break;
            default:
                COMMON_ERROR("Common/SetpointProperties.cpp", 106, $"setpoint character type {occupancy_part} (of {name}) is not pc, npc, none, or rpc\n");
                break;
        }

        role = part;
        if (!int.TryParse(number, NumberStyles.AllowLeadingWhite | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out zone))
        {
            zone = LeadingNumber.Integer(number);
            COMMON_ERROR("Common/SetpointProperties.cpp", 114, $"setpoint zone number {number} (of {name}) is not a number\n");
        }
        set_segment(segment_part);

        switch (posture_part)
        {
            case "stand":
                posture = 0;
                break;
            case "sitlow":
                posture = 1;
                break;
            case "sithigh":
                posture = 2;
                break;
            default:
                if (!special)
                {
                    COMMON_ERROR("Common/SetpointProperties.cpp", 135, $"invalid posture {posture_part} in setpoint marker {name} - if this is a special relocation marker, mark it with Zs\n");
                }
                posture = 3;
                break;
        }
    }

    public string? combine_to_name()
    {
        if (!valid)
        {
            return null;
        }

        StringBuilder name = new(special ? "Zs/" : "Zg/");

        switch (occupancy)
        {
            case 1:
                name.Append("pc/");
                break;
            case 2:
                name.Append("rpc/");
                break;
            case 0:
                name.Append("npc/");
                break;
            default:
                COMMON_ERROR("Common/SetpointProperties.cpp", 166, "Invalid occupancy value for setpoint\n");
                break;
        }

        name.Append(role).Append('/');
        name.Append(zone.ToString(zone < 0 ? "0" : "00", CultureInfo.InvariantCulture)).Append('/');
        name.Append(segment).Append('/');

        switch (posture)
        {
            case 0:
                name.Append("stand");
                break;
            case 1:
                name.Append("sitlow");
                break;
            case 2:
                name.Append("sithigh");
                break;
            case 3:
                name.Append("special");
                break;
            default:
                COMMON_ERROR("Common/SetpointProperties.cpp", 193, "Invalid posture value for setpoint\n");
                break;
        }
        return name.ToString();
    }
}

