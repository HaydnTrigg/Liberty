using System;

namespace Liberty.Client.Interface;

public class UITableState
{
    public float[] Rows = [];

    public float[] Columns = [];

    public void Save(RegistryKeyStack key)
    {
        if (Columns.Length != 0)
        {
            key.Top()?.SetValue("Columns", global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(Columns.AsSpan()).ToArray(),
                global::Microsoft.Win32.RegistryValueKind.Binary);
        }
        if (Rows.Length != 0)
        {
            key.Top()?.SetValue("Rows", global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(Rows.AsSpan()).ToArray(),
                global::Microsoft.Win32.RegistryValueKind.Binary);
        }
    }

    public bool Load(RegistryKeyStack key)
    {
        ReadFloats(key, "Columns", ref Columns);
        ReadFloats(key, "Rows", ref Rows);
        return true;
    }

    internal static void ReadFloats(RegistryKeyStack key, string? name, ref float[] values)
    {
        int size = UIFastTable.GetBinarySize(key, name);
        if (size == -1)
            return;

        float[] data = new float[(uint)size / sizeof(float) + 1];
        if (UIFastTable.GetBinary(key, name, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()), (uint)size) == size)
        {
            values = data[..(int)((uint)size / sizeof(float))];
        }
    }
}
