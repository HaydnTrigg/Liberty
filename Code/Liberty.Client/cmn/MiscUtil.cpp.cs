
namespace Liberty.Client;
using static Liberty.Client.MiscUtil_cpp;
using static Liberty.Client.FmtStrIds;

public static partial class FmtStr_Client
{
    public static int sprintf(this FmtStr self, ref string buffer, int count)
    {
        int start = 0;
        int end = count;
        if (end == start)
        {
            return 0;
        }

        char[] chars = new char[count];
        int position = start;
        chars[position] = '\0';
        buffer = "";
        if (self.strid == 0)
        {
            return 0;
        }

        string format = "";
        LoadResourceString(self.strid, ref format, 4096);

        int p = 0;
        bool percent = false;
        bool tooLong = true;
        while (position < end)
        {
            char c = CRuntime.CharAt(format, p);
            if (c == 0)
            {
                tooLong = false;
                break;
            }

            p++;
            if (c == '%')
            {
                percent = true;
                continue;
            }

            if (!percent)
            {
                chars[position++] = c;
                if (position == end)
                {
                    tooLong = false;
                    break;
                }

                chars[position] = '\0';
                continue;
            }

            percent = false;
            char[] digits = new char[64];
            uint n = 0;
            while (CRuntime.CharAt(format, p) >= '0' && CRuntime.CharAt(format, p) <= '9')
            {
                digits[n++] = CRuntime.CharAt(format, p);
                if (n >= 63)
                {
                    break;
                }

                p++;
            }

            digits[n] = '\0';
            byte index = (byte)CRuntime._wtoi(Text.FromWide(digits));

            int variant = -1;
            if (CRuntime.CharAt(format, p) == 'v')
            {
                sbyte v = (sbyte)CRuntime.CharAt(format, p + 1);
                if (v >= '0' && v <= '9')
                {
                    p += 2;
                    variant = v - '0';
                }
            }

            FmtStr.Val? val = self.find_val(index, c);
            if (val == null)
            {
                continue;
            }

            uint value = val.value is uint bits ? bits : 0;
            switch (c)
            {
                case 's':
                    if (value != IDS_NONE)
                    {
                        AppendResourceString(chars, ref position, end, value);
                    }
                    break;

                case 'd':
                    {
                        string number = "";
                        FormatNumber(ref number, (int)value, IDS_NUMBER_PREFIX);
                        int length = number.Length;
                        if (position + length < end)
                        {
                            number.CopyTo(0, chars, position, length);
                            chars[position + length] = '\0';
                            position += length;
                        }
                    }
                    break;

                case 'S':
                    if (Universe.get_system(value) is Universe.ISystem system)
                    {
                        AppendResourceString(chars, ref position, end, system.get_name());
                    }
                    break;

                case 'B':
                    if (Universe.get_base(value) is Universe.IBase @base)
                    {
                        AppendResourceString(chars, ref position, end, @base.get_name());
                    }
                    break;

                case 'R':
                    AppendReputationName((int)value, chars, ref position, end);
                    break;

                case 'F':
                    {
                        uint id = Reputation.get_name(value);
                        if (id == unchecked((uint)-1))
                        {
                            break;
                        }

                        if (variant < 0)
                        {
                            AppendResourceString(chars, ref position, end, id);
                        }
                        else if (id - IDS_FACTION_FIRST < FACTION_COUNT)
                        {
                            AppendResourceString(chars, ref position, end, FACTION_COUNT * (uint)variant + (id - IDS_FACTION_FIRST) + IDS_FACTION_VARIANTS);
                        }
                    }
                    break;

                case 'G':
                    if (GoodList.find_by_id(value) is GoodInfo good)
                    {
                        AppendResourceString(chars, ref position, end, (uint)good.idsName);
                    }
                    break;

                case 'N':
                    if (val.value != null)
                    {
                        AppendResourceString(chars, ref position, end, ((FmtStr.NavMarker)val.value).idsName);
                    }
                    break;

                case 'Z':
                    {
                        Universe.IZone? zone = Universe.get_zone(value);
                        if (zone != null)
                        {
                            uint name = zone.get_name();
                            if (variant < 0)
                            {
                                AppendResourceString(chars, ref position, end, name);
                            }
                            else if (name - IDS_ZONE_FIRST < ZONE_COUNT)
                            {
                                AppendResourceString(chars, ref position, end, (uint)(200 * variant) + (name - IDS_ZONE_FIRST) + IDS_ZONE_VARIANTS);
                            }
                        }
                        else if (value < MAP_GRID_CELLS)
                        {
                            uint row = ((value >> 3) & 7) + IDS_GRID_LETTERS;
                            uint column = (value & 7) + IDS_GRID_DIGITS;
                            AppendResourceString(chars, ref position, end, variant < 0 ? IDS_SECTOR : (uint)(200 * variant) + IDS_SECTOR_VARIANTS);
                            AppendResourceString(chars, ref position, end, IDS_SPACE);
                            AppendResourceString(chars, ref position, end, column);
                            AppendResourceString(chars, ref position, end, row);
                        }
                    }
                    break;

                case '!':
                    if (val.value != null)
                    {
                        FmtStr nested = (FmtStr)val.value;
                        string text = "";
                        int written = nested.sprintf(ref text, end - position);
                        global::System.MemoryExtensions.AsSpan(chars, position, written + 1).Clear();
                        text.CopyTo(global::System.MemoryExtensions.AsSpan(chars, position));
                        position += written;
                    }
                    break;

                case 'I':
                    if (value < DESCRIPTION_COUNT)
                    {
                        int v = variant > 0 ? variant : 0;
                        AppendResourceString(chars, ref position, end, DESCRIPTION_COUNT * (uint)v + value + IDS_INSTALLATIONS);
                    }
                    break;

                case 'L':
                    if (value < DESCRIPTION_COUNT)
                    {
                        int v = variant > 0 ? variant : 0;
                        AppendResourceString(chars, ref position, end, DESCRIPTION_COUNT * (uint)v + value + IDS_LOOT);
                    }
                    break;
            }
        }

        if (tooLong)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: FmtStr::sprintf(): mad_lib %u (%S) was too long, please shorten", "Lancer/cmn/MiscUtil.cpp", 437, self.strid, Text.FromWide(chars));
        }

        if (position >= end)
        {
            position = end - 1;
        }

        chars[position] = '\0';
        buffer = Text.FromWide(chars);
        return position - start;
    }
}

public static partial class Globals
{
    public static void AppendResourceString(char[] chars, ref int dst, int end, uint id)
    {
        string text = "";
        int length = LoadResourceString(id, ref text, end - dst);
        if (length == 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to load ids: %u", "Lancer/cmn/MiscUtil.cpp", 48, id);
        }

        if (end - dst >= 1)
        {
            global::System.MemoryExtensions.AsSpan(chars, dst, length + 1).Clear();
            text.CopyTo(global::System.MemoryExtensions.AsSpan(chars, dst));
        }

        dst += length;

        if (end == dst)
        {
            --dst;
            chars[dst] = '\0';
            ++dst;
        }
    }

    public static int LoadModelInstance(string? file, global::Liberty.Files.FileSystems.FileSystem? parent, ModelAnimations? animations, int reserved, StdVector<Archetype_Client.MaterialLibRef>? libs, StdVector<MaterialLibEntry?>? loaded, ref int archetype)
    {
        int instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        int arch = DALib.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
        if (arch != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref archetype))
            {
                archetype = arch;
            }

            instance = DALib.Engine.CreateInstance(arch, null);
            DALib.Engine.ReleaseArchetype(arch);
            if (animations != null)
            {
                global::Liberty.Files.FileSystems.FileSystem? fs1 = null;
                DAEngine_create_filesystem(file, ref fs1, null);
                animations.set_scripts(DALib.Anim.CreateScriptSetArchetype(fs1!));
                DAEngine_release_filesystem(ref fs1);
            }

            return instance;
        }

        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        DAEngine_create_filesystem(file, ref fs, null);
        if (fs == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: file (%s) does not exist.", "Lancer/cmn/MiscUtil.cpp", 120, file);
            return instance;
        }

        MaterialLibEntry? lib = MaterialLib_LoadFrom(fs, file, true, -1);
        MaterialLibEntry?[] libList = new MaterialLibEntry?[5];
        int count = MaterialLib_LoadList(libs, libList, 5);

        int loadedArch = 0;
        bool ok = Archetype.Load(fs, ref loadedArch, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Scene.Animation.ScriptSet?>());
        if (!ok)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: couldnt load archetype (%s) .", "Lancer/cmn/MiscUtil.cpp", 133, file);
        }
        else
        {
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref archetype))
            {
                archetype = loadedArch;
            }

            instance = DALib.Engine.CreateInstance(loadedArch, null);
            DALib.Engine.ReleaseArchetype(loadedArch);
            if (animations != null)
            {
                animations.set_scripts(DALib.Anim.CreateScriptSetArchetype(fs));
            }
        }

        DAEngine_release_filesystem(ref fs);

        if (ok && loaded != null)
        {
            loaded.push_back(lib);
            for (int i = 0; i < count; i++)
            {
                loaded.push_back(libList[i]);
            }
        }
        else
        {
            MaterialLib_Release(ref lib);
            for (int i = 0; i < count; i++)
            {
                MaterialLib_Release(ref libList[i]);
            }
        }

        return instance;
    }

    public static string? LoadResourceStringCopy(ref string? copy, uint id)
    {
        string buffer = "";
        if (LoadResourceString(id, ref buffer, 1024) == 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to find string resource %d\n", "Lancer/cmn/MiscUtil.cpp", 177, id);
        }

        return malloc_wstrcpy(ref copy, buffer);
    }

    public static int LoadTextureLibrary(string? file)
    {
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        uint library = unchecked((uint)-1);
        DAEngine_create_filesystem(file, ref fs, "UTF");
        ClientDALib.TextureLib!.LoadLibrary(fs, out library);
        DAEngine_release_filesystem(ref fs);
        return (int)library;
    }

    public static global::Liberty.Graphics.GraphicsResult ReleaseTextureLibrary(int library)
    {
        return ClientDALib.TextureLib!.FreeLibrary((uint)library);
    }

    public static int LoadMaterialLibrary(string? file)
    {
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        uint library = unchecked((uint)-1);
        DAEngine_create_filesystem(file, ref fs, null);
        ClientDALib.MaterialLib!.LoadLibrary(fs, out library);
        ClientDALib.MaterialLib.VerifyLibrary(library, 0, 1.0f);
        ClientDALib.MaterialLib.UpdateLibrary(library, 0.0f);
        DAEngine_release_filesystem(ref fs);
        return (int)library;
    }

    public static bool IsVisible(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector position, float radius)
    {
        Vector view = camera!.InverseTransform.RotateTranslate(position);
        return camera.ObjectVisibility(view, radius) >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
    }
}

internal static partial class MiscUtil_cpp
{
    internal static void AppendReputationName(int rep, char[] chars, ref int dst, int end)
    {
        FmtStr first = new FmtStr();
        FmtStr last = new FmtStr();
        string? name = null;
        Reputation.Vibe.GetName(rep, first, last, ref name);

        string buffer = "";
        if (name == null || name.Length == 0)
        {
            last.sprintf(ref buffer, 24);
            Reputation.Vibe.SetName(rep, first, last, buffer);
            name = buffer;
        }

        uint room = (uint)(end - dst - 1);
        int length = (int)(room < (uint)name.Length ? room : (uint)name.Length);
        name.CopyTo(0, chars, dst, length);
        dst += length;
        chars[dst] = '\0';
    }
}
