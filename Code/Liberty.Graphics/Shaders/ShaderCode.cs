using System;
using System.IO;

namespace Liberty.Graphics.Shaders;

internal static class ShaderCode
{
    public static byte[] Load(string file, string entry)
    {
        string name = $"{file}.{entry}.cso";
        using Stream stream = typeof(ShaderCode).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Liberty.Graphics has no shader {name}.");
        byte[] code = new byte[stream.Length];
        stream.ReadExactly(code);
        return code;
    }
}
