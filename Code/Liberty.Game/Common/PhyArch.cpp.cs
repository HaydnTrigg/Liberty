using System.Collections.Generic;
using System.Text;
using System;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.PhyArch_cpp;

public static partial class PhyArch
{
    public partial class Part
    {
        public Part()
        {
            @fixed = true;
            surface = null;
        }

        protected virtual void Destruct()
        {
            if (surface != null)
            {
                surface.Release();
            }
        }

        public void Delete() => Destruct();

        public void clear()
        {
            @fixed = true;
            if (surface != null)
            {
                surface.Release();
                surface = null;
            }
            extentsMin = new Vector(0.0f, 0.0f, 0.0f);
            extentsMax = new Vector(0.0f, 0.0f, 0.0f);
            hardpoints.Clear();
        }
    }
}

public static partial class PhyArch
{
    public static void LoadSurfaces(string? file, Dictionary<uint, PhyArch.Part> parts)
    {
        global::Liberty.Files.FileSystems.FileSystem? sur = null;
        try
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(file, "DOS");
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out sur) != global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                return;
            }

            uint bytes_read;
            global::System.Span<byte> header = stackalloc byte[4];
            if (!sur!.Read(0, header, out bytes_read) || bytes_read != 4)
            {
                return;
            }

            float version = 1.0f;
            if (Ascii.EqualsIgnoreCase(header, "vers"u8))
            {
                if (!read_float(sur, ref version))
                {
                    return;
                }
            }
            if (version != SUR_VERSION)
            {
                COMMON_WARNING("Common/PhyArch.cpp", 121, string.Create(global::System.Globalization.CultureInfo.InvariantCulture, $"{file} uses old format, must be rebuilt to version {SUR_VERSION:F6}.  Non-ignorable."));
                return;
            }

            global::System.Span<byte> type = stackalloc byte[4];
            while (true)
            {
                uint id = 0;
                if (!read_uint(sur, ref id))
                {
                    return;
                }

                if (!parts.TryGetValue(id, out PhyArch.Part? part))
                {
                    part = new PhyArch.Part();
                    parts.Add(id, part);
                }
                else
                {
                    COMMON_ERROR("Common/PhyArch.cpp", 137, $"Error reading {file}. Duplicate part ids: {id}. Second used.");
                    part.clear();
                }

                int count = 0;
                read_int(sur, ref count);
                for (int i = 0; i < count; i++)
                {
                    sur.Read(0, type, out bytes_read);
                    if (Ascii.EqualsIgnoreCase(type, "surf"u8))
                    {
                        int size = 0;
                        read_int(sur, ref size);
                        byte[] data = new byte[size];
                        sur.Read(0, data, out bytes_read);
                        if (part.surface != null)
                        {
                            part.surface.Release();
                        }
                        part.surface = global::Liberty.Physics.PhysicsSurface.FromBytes(data);
                    }
                    else if (Ascii.EqualsIgnoreCase(type, "exts"u8))
                    {
                        read_vector(sur, ref part.extentsMin);
                        read_vector(sur, ref part.extentsMax);
                    }
                    else if (Ascii.EqualsIgnoreCase(type, "!fxd"u8))
                    {
                        part.@fixed = false;
                    }
                    else if (Ascii.EqualsIgnoreCase(type, "hpid"u8))
                    {
                        int hardpoints = 0;
                        read_int(sur, ref hardpoints);
                        for (int j = 0; j < hardpoints; j++)
                        {
                            uint hardpoint = 0;
                            read_uint(sur, ref hardpoint);
                            part.hardpoints.Add(hardpoint);
                        }
                    }
                    else
                    {
                        COMMON_ERROR("Common/PhyArch.cpp", 178, $"File({file}) Part({id}) contains unrecognized info type. Aborting.");
                        return;
                    }
                }
            }
        }
        finally
        {
            sur?.Release();
        }
    }

    private static bool read_uint(global::Liberty.Files.FileSystems.FileSystem sur, ref uint value)
    {
        global::System.Span<byte> bytes = stackalloc byte[4];
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        bool read = sur.Read(0, bytes, out uint bytes_read) && bytes_read == 4;
        value = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return read;
    }

    private static bool read_int(global::Liberty.Files.FileSystems.FileSystem sur, ref int value)
    {
        uint bits = unchecked((uint)value);
        bool read = read_uint(sur, ref bits);
        value = unchecked((int)bits);
        return read;
    }

    private static bool read_float(global::Liberty.Files.FileSystems.FileSystem sur, ref float value)
    {
        uint bits = global::System.BitConverter.SingleToUInt32Bits(value);
        bool read = read_uint(sur, ref bits);
        value = global::System.BitConverter.UInt32BitsToSingle(bits);
        return read;
    }

    private static void read_vector(global::Liberty.Files.FileSystems.FileSystem sur, ref Vector value)
    {
        read_float(sur, ref value.X);
        read_float(sur, ref value.Y);
        read_float(sur, ref value.Z);
    }

    public static PhyArch.Part? GetDefaultPart()
    {
        if (default_part.surface == null)
        {
            global::System.ReadOnlySpan<Vector> points =
            [
                new Vector(-0.5f, -0.5f, 0.5f),
                new Vector(0.5f, -0.5f, 0.5f),
                new Vector(0.5f, 0.5f, 0.5f),
                new Vector(-0.5f, 0.5f, 0.5f),
                new Vector(0.0f, 0.0f, -0.5f),
            ];
            default_part.surface = global::Liberty.Physics.PhysicsSurface.FromConvexPoints(points);
            default_part.extentsMin = new Vector(-0.5f, -0.5f, -0.5f);
            default_part.extentsMax = new Vector(0.5f, 0.5f, 0.5f);
        }
        return default_part;
    }
}

internal static partial class PhyArch_cpp
{
    internal const float SUR_VERSION = 2.0f;
    internal static PhyArch.Part default_part = new();
}
