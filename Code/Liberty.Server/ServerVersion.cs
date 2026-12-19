using System;
using System.Diagnostics;

namespace Liberty.Server;

internal static class ServerVersion
{
    private static readonly FileVersionInfo s_file = FileVersionInfo.GetVersionInfo(Environment.ProcessPath ?? "");

    public static int Major => s_file.ProductMajorPart & 0xFF;

    public static int Minor => s_file.ProductMinorPart & 0xFF;

    public static int Build => s_file.ProductPrivatePart & 0xFFFF;

    public static int Packed => Major << 24 | Minor << 16 | Build;

    public static string Text => $"Version {Major}.{Minor} Build {Build}";
}
