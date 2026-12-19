using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Liberty.Files;
using Liberty.Physics.World;

namespace Liberty.Game.Common;

public static class PhysicsArchetype
{
    public class Part
    {
        public bool Fixed;
        public PhysicsSurface? Surface;
        public Vector ExtentsMin;
        public Vector ExtentsMax;
        public HashSet<uint> Hardpoints = [];

        public Part Clone()
        {
            Part copy = new();
            copy.Fixed = Fixed;
            copy.Surface = Surface;
            copy.ExtentsMin = ExtentsMin;
            copy.ExtentsMax = ExtentsMax;
            copy.Hardpoints = [.. Hardpoints];
            return copy;
        }

        public Part()
        {
            Fixed = true;
        }

        public void Clear()
        {
            Fixed = true;
            Surface = null;
            ExtentsMin = new Vector(0.0f, 0.0f, 0.0f);
            ExtentsMax = new Vector(0.0f, 0.0f, 0.0f);
            Hardpoints.Clear();
        }
    }

    internal const float SurfaceFileVersion = 2.0f;

    internal static PhysicsArchetype.Part s_defaultPart = new();

    public static void LoadSurfaces(string? file, Dictionary<uint, PhysicsArchetype.Part> parts)
    {
        if (DataFolder.ReadAllBytes(file) is not byte[] bytes)
        {
            return;
        }
        using MemoryStream surfaceFile = new(bytes, writable: false);
        Span<byte> header = stackalloc byte[4];
        if (surfaceFile.Read(header) != 4)
        {
            return;
        }

        float version = 1.0f;
        if (Ascii.EqualsIgnoreCase(header, "vers"u8))
        {
            if (!ReadFloat(surfaceFile, ref version))
            {
                return;
            }
        }
        if (version != SurfaceFileVersion)
        {
            Log.Warning(string.Create(CultureInfo.InvariantCulture, $"{file} uses old format, must be rebuilt to version {SurfaceFileVersion:F6}.  Non-ignorable."));
            return;
        }

        Span<byte> type = stackalloc byte[4];
        while (true)
        {
            uint id = 0;
            if (!ReadUint(surfaceFile, ref id))
            {
                return;
            }

            if (!parts.TryGetValue(id, out PhysicsArchetype.Part? part))
            {
                part = new PhysicsArchetype.Part();
                parts.Add(id, part);
            }
            else
            {
                Log.Error($"Error reading {file}. Duplicate part ids: {id}. Second used.");
                part.Clear();
            }

            int count = 0;
            ReadInt(surfaceFile, ref count);
            for (int chunkIndex = 0; chunkIndex < count; chunkIndex++)
            {
                surfaceFile.Read(type);
                if (Ascii.EqualsIgnoreCase(type, "surf"u8))
                {
                    int size = 0;
                    ReadInt(surfaceFile, ref size);
                    byte[] data = new byte[size];
                    surfaceFile.Read(data);
                    part.Surface = PhysicsSurface.FromBytes(data);
                }
                else if (Ascii.EqualsIgnoreCase(type, "exts"u8))
                {
                    ReadVector(surfaceFile, ref part.ExtentsMin);
                    ReadVector(surfaceFile, ref part.ExtentsMax);
                }
                else if (Ascii.EqualsIgnoreCase(type, "!fxd"u8))
                {
                    part.Fixed = false;
                }
                else if (Ascii.EqualsIgnoreCase(type, "hpid"u8))
                {
                    int hardpoints = 0;
                    ReadInt(surfaceFile, ref hardpoints);
                    for (int hardpointIndex = 0; hardpointIndex < hardpoints; hardpointIndex++)
                    {
                        uint hardpoint = 0;
                        ReadUint(surfaceFile, ref hardpoint);
                        part.Hardpoints.Add(hardpoint);
                    }
                }
                else
                {
                    Log.Error($"File({file}) Part({id}) contains unrecognized info type. Aborting.");
                    return;
                }
            }
        }
    }

    private static bool ReadUint(Stream surfaceFile, ref uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        bool read = surfaceFile.Read(bytes) == 4;
        value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return read;
    }

    private static bool ReadInt(Stream surfaceFile, ref int value)
    {
        uint bits = unchecked((uint)value);
        bool read = ReadUint(surfaceFile, ref bits);
        value = unchecked((int)bits);
        return read;
    }

    private static bool ReadFloat(Stream surfaceFile, ref float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        bool read = ReadUint(surfaceFile, ref bits);
        value = BitConverter.UInt32BitsToSingle(bits);
        return read;
    }

    private static void ReadVector(Stream surfaceFile, ref Vector value)
    {
        ReadFloat(surfaceFile, ref value.X);
        ReadFloat(surfaceFile, ref value.Y);
        ReadFloat(surfaceFile, ref value.Z);
    }

    private static ReadOnlySpan<byte> DefaultPartSurface =>
    [
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0x3E, 0x02, 0x00, 0x80, 0x3D,
        0x03, 0x00, 0x80, 0x3D, 0xC4, 0xD0, 0x90, 0x3D, 0x00, 0x00, 0x40, 0x3F, 0xEC, 0x00, 0x00, 0x00,
        0x30, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x1C, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0xD7, 0xB3, 0x5D, 0x3F, 0x91, 0x91, 0x91, 0x00, 0x70, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x06, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00,
        0x00, 0x00, 0x06, 0x00, 0x01, 0x00, 0x08, 0x00, 0x02, 0x00, 0x0C, 0x00, 0x01, 0x20, 0x00, 0x00,
        0x00, 0x00, 0x10, 0x00, 0x03, 0x00, 0x0B, 0x00, 0x01, 0x00, 0xFA, 0x7F, 0x02, 0x50, 0x00, 0x00,
        0x04, 0x00, 0x04, 0x00, 0x02, 0x00, 0xF8, 0x7F, 0x01, 0x00, 0x08, 0x00, 0x03, 0x40, 0x00, 0x00,
        0x02, 0x00, 0xFC, 0x7F, 0x04, 0x00, 0x08, 0x00, 0x00, 0x00, 0xF4, 0x7F, 0x04, 0x30, 0x00, 0x00,
        0x01, 0x00, 0xF5, 0x7F, 0x03, 0x00, 0x05, 0x00, 0x04, 0x00, 0xF8, 0x7F, 0x05, 0x20, 0x00, 0x00,
        0x03, 0x00, 0xF0, 0x7F, 0x00, 0x00, 0xF8, 0x7F, 0x04, 0x00, 0xFB, 0x7F, 0x00, 0x00, 0x00, 0xBF,
        0x00, 0x00, 0x00, 0xBF, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3F,
        0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xBF,
        0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3F,
        0x00, 0x00, 0x00, 0xBF, 0x00, 0x00, 0x00, 0x3F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xBF, 0x00, 0x00, 0x00, 0x00,
    ];

    public static PhysicsArchetype.Part GetDefaultPart()
    {
        if (s_defaultPart.Surface == null)
        {
            s_defaultPart.Surface = PhysicsSurface.FromBytes(DefaultPartSurface);
            s_defaultPart.ExtentsMin = new Vector(-0.5f, -0.5f, -0.5f);
            s_defaultPart.ExtentsMax = new Vector(0.5f, 0.5f, 0.5f);
        }
        return s_defaultPart;
    }
}
