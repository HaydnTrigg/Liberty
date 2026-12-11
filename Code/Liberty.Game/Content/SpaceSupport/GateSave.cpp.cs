
namespace Liberty.Game.Content;
using System.IO;
using static System.FormattableString;

public static partial class Globals
{
    public static void SaveLockedGates(TextWriter? file)
    {
        VectorSet<uint> gates = new();

        GetLockedGates(ALL_OBJECTS, gates);
        if (ContentModule.Current.npc_locked_gates.Count != 0 || gates.Count != 0)
        {
            file!.WriteLine("[locked_gates]");
        }
        foreach (uint gate in ContentModule.Current.npc_locked_gates)
        {
            file!.WriteLine(Invariant($"npc_locked_gate = {gate}"));
        }
        foreach (uint gate in gates)
        {
            file!.WriteLine(Invariant($"locked_gate = {gate}"));
        }
    }

    public static void LoadLockedGates(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("locked_gates"))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (ini.is_value("locked_gate"))
                {
                    uint gate = (uint)ini.get_value_int(0);

                    LockGate(ALL_OBJECTS, gate);
                }
                else if (ini.is_value("npc_locked_gate"))
                {
                    uint gate = (uint)ini.get_value_int(0);

                    LockGateForNpcs(gate);
                }
            }
        }
    }
}
