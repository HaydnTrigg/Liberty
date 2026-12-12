using System;
using System.Globalization;
using System.Text;

namespace Liberty.Game.Common;

public class SetpointProperties
{
    public bool Valid;

    public bool Special;

    public int Occupancy;

    public string Role = "";

    public int Zone;

    public string Segment = "";

    public int Posture;

    public SetpointProperties()
    {
        Clear();
    }

    public void Clear()
    {
        Valid = false;
        Special = false;
        Occupancy = -1;
        Role = "";
        Zone = -1;
        Segment = "";
        Posture = -1;
    }

    public void SetSegment(string? text)
    {
        Segment = (text!.Length > 15 ? text[..15] : text).ToUpperInvariant();
    }

    public void ExtractFromName(string? name)
    {
        string[] parts = name!.ToLowerInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? Part(int index) => index < parts.Length ? parts[index] : null;
        string? prefix = Part(0);
        string? occupancyPart = Part(1);
        string? rolePart = Part(2);
        string? zonePart = Part(3);
        string? segmentPart = Part(4);
        string posturePart = Part(5) ?? "";

        if (prefix is not ("zs" or "zg"))
        {
            Valid = false;
            return;
        }
        if (occupancyPart == null || rolePart == null || zonePart == null || segmentPart == null)
        {
            GameLog.Error($"setpoint name {name} does not match naming convention");
            Valid = false;
            return;
        }
        Valid = true;

        Special = prefix == "zs";

        switch (occupancyPart)
        {
            case "pc":
                Occupancy = 1;
                break;
            case "npc":
                Occupancy = 0;
                break;
            case "none":
                Occupancy = -1;
                break;
            case "rpc":
                Occupancy = 2;
                break;
            default:
                GameLog.Error($"setpoint character type {occupancyPart} (of {name}) is not pc, npc, none, or rpc");
                break;
        }

        Role = rolePart;
        if (!int.TryParse(zonePart, NumberStyles.AllowLeadingWhite | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out Zone))
        {
            Zone = LeadingNumber.Integer(zonePart);
            GameLog.Error($"setpoint zone number {zonePart} (of {name}) is not a number");
        }
        SetSegment(segmentPart);

        switch (posturePart)
        {
            case "stand":
                Posture = 0;
                break;
            case "sitlow":
                Posture = 1;
                break;
            case "sithigh":
                Posture = 2;
                break;
            default:
                if (!Special)
                {
                    GameLog.Error($"invalid posture {posturePart} in setpoint marker {name} - if this is a special relocation marker, mark it with Zs");
                }
                Posture = 3;
                break;
        }
    }

    public string? CombineToName()
    {
        if (!Valid)
        {
            return null;
        }

        StringBuilder name = new(Special ? "Zs/" : "Zg/");

        switch (Occupancy)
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
                GameLog.Error("Invalid occupancy value for setpoint");
                break;
        }

        name.Append(Role).Append('/');
        name.Append(Zone.ToString(Zone < 0 ? "0" : "00", CultureInfo.InvariantCulture)).Append('/');
        name.Append(Segment).Append('/');

        switch (Posture)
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
                GameLog.Error("Invalid posture value for setpoint");
                break;
        }
        return name.ToString();
    }
}
