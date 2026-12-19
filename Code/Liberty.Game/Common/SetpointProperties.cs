using System;
using System.Globalization;
using System.Text;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public class SetpointProperties
{
    public bool Valid;

    public bool Special;

    public Occupancy Occupancy;

    public string Role = "";

    public int Zone;

    public string Segment = "";

    public Posture Posture;

    public SetpointProperties()
    {
        Clear();
    }

    public void Clear()
    {
        Valid = false;
        Special = false;
        Occupancy = Occupancy.None;
        Role = "";
        Zone = -1;
        Segment = "";
        Posture = Posture.None;
    }

    public void SetSegment(string text)
    {
        Segment = (text.Length > 15 ? text[..15] : text).ToUpperInvariant();
    }

    public void ExtractFromName(string name)
    {
        string[] parts = name.ToLowerInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries);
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
            Log.Error($"setpoint name {name} does not match naming convention");
            Valid = false;
            return;
        }
        Valid = true;

        Special = prefix == "zs";

        switch (occupancyPart)
        {
            case "pc":
                Occupancy = Occupancy.Player;
                break;
            case "npc":
                Occupancy = Occupancy.Npc;
                break;
            case "none":
                Occupancy = Occupancy.None;
                break;
            case "rpc":
                Occupancy = Occupancy.OtherPlayer;
                break;
            default:
                Log.Error($"setpoint character type {occupancyPart} (of {name}) is not pc, npc, none, or rpc");
                break;
        }

        Role = rolePart;
        if (!int.TryParse(zonePart, NumberStyles.AllowLeadingWhite | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out Zone))
        {
            Zone = Numbers.ParseClampedInt(zonePart);
            Log.Error($"setpoint zone number {zonePart} (of {name}) is not a number");
        }
        SetSegment(segmentPart);

        switch (posturePart)
        {
            case "stand":
                Posture = Posture.Stand;
                break;
            case "sitlow":
                Posture = Posture.SitLow;
                break;
            case "sithigh":
                Posture = Posture.SitHigh;
                break;
            default:
                if (!Special)
                {
                    Log.Error($"invalid posture {posturePart} in setpoint marker {name} - if this is a special relocation marker, mark it with Zs");
                }
                Posture = Posture.Special;
                break;
        }
    }

    public string RequiredCombinedName => CombineToName() ?? throw new InvalidOperationException("The properties are not those of a setpoint name.");

    public string? CombineToName()
    {
        if (!Valid)
        {
            return null;
        }

        StringBuilder name = new(Special ? "Zs/" : "Zg/");

        switch (Occupancy)
        {
            case Occupancy.Player:
                name.Append("pc/");
                break;
            case Occupancy.OtherPlayer:
                name.Append("rpc/");
                break;
            case Occupancy.Npc:
                name.Append("npc/");
                break;
            default:
                Log.Error("Invalid occupancy value for setpoint");
                break;
        }

        name.Append(Role).Append('/');
        name.Append(Zone.ToString(Zone < 0 ? "0" : "00", CultureInfo.InvariantCulture)).Append('/');
        name.Append(Segment).Append('/');

        switch (Posture)
        {
            case Posture.Stand:
                name.Append("stand");
                break;
            case Posture.SitLow:
                name.Append("sitlow");
                break;
            case Posture.SitHigh:
                name.Append("sithigh");
                break;
            case Posture.Special:
                name.Append("special");
                break;
            default:
                Log.Error("Invalid posture value for setpoint");
                break;
        }
        return name.ToString();
    }
}
