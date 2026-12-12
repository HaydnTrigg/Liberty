using System.Collections.Generic;
using System.Text;

namespace Liberty.Game.Common;

public static class PhysicsArchetype
{
    public class Part
    {
        public bool Fixed;
        public global::Liberty.Physics.World.PhysicsSurface? Surface;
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
            if (copy.Surface != null)
            {
                copy.Surface.AddReference();
            }
            return copy;
        }

        public Part()
        {
            Fixed = true;
            Surface = null;
        }

        protected virtual void Destruct()
        {
            if (Surface != null)
            {
                Surface.Release();
            }
        }

        public void Delete() => Destruct();

        public void Clear()
        {
            Fixed = true;
            if (Surface != null)
            {
                Surface.Release();
                Surface = null;
            }
            ExtentsMin = new Vector(0.0f, 0.0f, 0.0f);
            ExtentsMax = new Vector(0.0f, 0.0f, 0.0f);
            Hardpoints.Clear();
        }
    }

    internal const float SurfaceFileVersion = 2.0f;

    internal static PhysicsArchetype.Part s_defaultPart = new();

    public static void LoadSurfaces(string? file, Dictionary<uint, PhysicsArchetype.Part> parts)
    {
        global::Liberty.Files.FileSystems.FileSystem? surfaceFile = null;
        try
        {
            var description = new global::Liberty.Files.FileSystems.OpenDescription(file, "DOS");
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(description, out surfaceFile) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                return;
            }

            uint bytesRead;
            global::System.Span<byte> header = stackalloc byte[4];
            if (!surfaceFile!.Read(0, header, out bytesRead) || bytesRead != 4)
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
                GameLog.Warning(string.Create(global::System.Globalization.CultureInfo.InvariantCulture, $"{file} uses old format, must be rebuilt to version {SurfaceFileVersion:F6}.  Non-ignorable."));
                return;
            }

            global::System.Span<byte> type = stackalloc byte[4];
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
                    GameLog.Error($"Error reading {file}. Duplicate part ids: {id}. Second used.");
                    part.Clear();
                }

                int count = 0;
                ReadInt(surfaceFile, ref count);
                for (int chunkIndex = 0; chunkIndex < count; chunkIndex++)
                {
                    surfaceFile.Read(0, type, out bytesRead);
                    if (Ascii.EqualsIgnoreCase(type, "surf"u8))
                    {
                        int size = 0;
                        ReadInt(surfaceFile, ref size);
                        byte[] data = new byte[size];
                        surfaceFile.Read(0, data, out bytesRead);
                        if (part.Surface != null)
                        {
                            part.Surface.Release();
                        }
                        part.Surface = global::Liberty.Physics.World.PhysicsSurface.FromBytes(data);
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
                        GameLog.Error($"File({file}) Part({id}) contains unrecognized info type. Aborting.");
                        return;
                    }
                }
            }
        }
        finally
        {
            surfaceFile?.Release();
        }
    }

    private static bool ReadUint(global::Liberty.Files.FileSystems.FileSystem surfaceFile, ref uint value)
    {
        global::System.Span<byte> bytes = stackalloc byte[4];
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        bool read = surfaceFile.Read(0, bytes, out uint bytesRead) && bytesRead == 4;
        value = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return read;
    }

    private static bool ReadInt(global::Liberty.Files.FileSystems.FileSystem surfaceFile, ref int value)
    {
        uint bits = unchecked((uint)value);
        bool read = ReadUint(surfaceFile, ref bits);
        value = unchecked((int)bits);
        return read;
    }

    private static bool ReadFloat(global::Liberty.Files.FileSystems.FileSystem surfaceFile, ref float value)
    {
        uint bits = global::System.BitConverter.SingleToUInt32Bits(value);
        bool read = ReadUint(surfaceFile, ref bits);
        value = global::System.BitConverter.UInt32BitsToSingle(bits);
        return read;
    }

    private static void ReadVector(global::Liberty.Files.FileSystems.FileSystem surfaceFile, ref Vector value)
    {
        ReadFloat(surfaceFile, ref value.X);
        ReadFloat(surfaceFile, ref value.Y);
        ReadFloat(surfaceFile, ref value.Z);
    }

    public static PhysicsArchetype.Part? GetDefaultPart()
    {
        if (s_defaultPart.Surface == null)
        {
            global::System.ReadOnlySpan<Vector> points =
            [
                new Vector(-0.5f, -0.5f, 0.5f),
                new Vector(0.5f, -0.5f, 0.5f),
                new Vector(0.5f, 0.5f, 0.5f),
                new Vector(-0.5f, 0.5f, 0.5f),
                new Vector(0.0f, 0.0f, -0.5f),
            ];
            s_defaultPart.Surface = global::Liberty.Physics.World.PhysicsSurface.FromConvexPoints(points);
            s_defaultPart.ExtentsMin = new Vector(-0.5f, -0.5f, -0.5f);
            s_defaultPart.ExtentsMax = new Vector(0.5f, 0.5f, 0.5f);
        }
        return s_defaultPart;
    }
}
