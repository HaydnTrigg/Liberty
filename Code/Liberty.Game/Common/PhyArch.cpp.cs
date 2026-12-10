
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
            hardpoints.clear();
        }
    }
}

public static partial class PhyArch
{
    public static bool LoadSurfaces(string? file, StdMap<uint, PhyArch.Part> parts)
    {
        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> sur = new();
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(file, "DOS");
        if (DALib.Data!.CreateInstance(desc, out sur.Out()) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return false;
        }

        uint bytes_read;
        global::System.Span<byte> header = stackalloc byte[5];
        if (!sur.ptr!.Read(0, header[..4], out bytes_read) || bytes_read != 4)
        {
            return false;
        }
        header[4] = 0;

        float version = 1.0f;
        if (CRuntime.StrICmp(CRuntime.FromAnsi(header), "vers") == 0)
        {
            if (!sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<float>(ref version)), out bytes_read) || bytes_read != 4)
            {
                return false;
            }
        }
        if (version != SUR_VERSION)
        {
            COMMON_WARNING("Common/PhyArch.cpp", 121, "%s uses old format, must be rebuilt to version %f.  Non-ignorable.", file, SUR_VERSION);
            return false;
        }

        global::System.Span<byte> type = stackalloc byte[5];
        while (true)
        {
            uint id = 0;
            if (!sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<uint>(ref id)), out bytes_read) || bytes_read != 4)
            {
                return true;
            }

            var inserted = parts.insert(new StdPair<uint, PhyArch.Part>(id, new PhyArch.Part()));
            PhyArch.Part part = inserted.first.Value.second;
            if (!inserted.second)
            {
                COMMON_ERROR("Common/PhyArch.cpp", 137, "Error reading %s. Duplicate part ids: %u. Second used.", file, id);
                part.clear();
            }

            int count = 0;
            sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<int>(ref count)), out bytes_read);
            for (int i = 0; i < count; i++)
            {
                sur.ptr.Read(0, type[..4], out bytes_read);
                type[4] = 0;
                if (CRuntime.StrICmp(CRuntime.FromAnsi(type), "surf") == 0)
                {
                    int size = 0;
                    sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<int>(ref size)), out bytes_read);
                    byte[] data = new byte[size];
                    sur.ptr.Read(0, data, out bytes_read);
                    if (part.surface != null)
                    {
                        part.surface.Release();
                    }
                    part.surface = global::Liberty.Physics.PhysicsSurface.FromBytes(data);
                }
                else if (CRuntime.StrICmp(CRuntime.FromAnsi(type), "exts") == 0)
                {
                    sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<Vector>(ref part.extentsMin)), out bytes_read);
                    sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<Vector>(ref part.extentsMax)), out bytes_read);
                }
                else if (CRuntime.StrICmp(CRuntime.FromAnsi(type), "!fxd") == 0)
                {
                    part.@fixed = false;
                }
                else if (CRuntime.StrICmp(CRuntime.FromAnsi(type), "hpid") == 0)
                {
                    int hardpoints = 0;
                    sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<int>(ref hardpoints)), out bytes_read);
                    for (int j = 0; j < hardpoints; j++)
                    {
                        uint hardpoint = 0;
                        sur.ptr.Read(0, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<uint>(ref hardpoint)), out bytes_read);
                        part.hardpoints.insert(hardpoint);
                    }
                }
                else
                {
                    COMMON_ERROR("Common/PhyArch.cpp", 178, "File(%s) Part(%u) contains unrecognized info type. Aborting.", file, id);
                    return false;
                }
            }
        }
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
