
namespace Liberty.Game.Content;
using static Liberty.Game.Content.GateSave_cpp;

public static partial class Globals
{
    public static void SaveLockedGates(CFile? file)
    {
        VectorSet<uint> gates = new();

        GetLockedGates(ALL_OBJECTS, gates);
        if (!DockState.npc_locked_gates.empty() || !gates.empty())
        {
            CFile.fprintf(file!, "[%s]\n", "locked_gates");
        }
        foreach (uint gate in DockState.npc_locked_gates)
        {
            CFile.fprintf(file!, "%s = %u\n", "npc_locked_gate", gate);
        }
        foreach (uint gate in gates)
        {
            CFile.fprintf(file!, "%s = %u\n", "locked_gate", gate);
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

internal static partial class GateSave_cpp
{
}
