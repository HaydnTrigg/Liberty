
using System.Collections.Generic;
using System;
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
            if (p == format.Length)
            {
                tooLong = false;
                break;
            }

            char c = format[p++];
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
            long indexNumber = 0;
            while (p < format.Length && char.IsAsciiDigit(format[p]))
            {
                indexNumber = Math.Min(indexNumber * 10 + format[p] - '0', int.MaxValue);
                p++;
            }

            byte index = (byte)indexNumber;

            int variant = -1;
            if (p + 1 < format.Length && format[p] == 'v' && char.IsAsciiDigit(format[p + 1]))
            {
                variant = format[p + 1] - '0';
                p += 2;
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
            GameLog.Warning($"Lancer/cmn/MiscUtil.cpp(437) : *** WARNING: FmtStr::sprintf(): mad_lib {self.strid} ({new string(chars, 0, position)}) was too long, please shorten");
        }

        if (position >= end)
        {
            position = end - 1;
        }

        buffer = new string(chars, 0, position);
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
            GameLog.Warning($"Lancer/cmn/MiscUtil.cpp(48) : *** WARNING: Failed to load ids: {id}");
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

    public static int LoadModelInstance(string? file, ModelAnimations? animations, IEnumerable<Archetype_Client.MaterialLibRef>? libs, List<MaterialLibEntry?>? loaded)
    {
        int archetype = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        return LoadModelInstance(file, animations, libs, loaded, ref archetype);
    }

    public static int LoadModelInstance(string? file, ModelAnimations? animations, IEnumerable<Archetype_Client.MaterialLibRef>? libs, List<MaterialLibEntry?>? loaded, ref int archetype)
    {
        int instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        int arch = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
        if (arch != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            archetype = arch;

            instance = EngineHost.Engine.CreateInstance(arch, null);
            EngineHost.Engine.ReleaseArchetype(arch);
            if (animations != null)
            {
                global::Liberty.Files.FileSystems.FileSystem? fs1 = null;
                DAEngine_create_filesystem(file, ref fs1, null);
                animations.set_scripts(EngineHost.Anim.CreateScriptSetArchetype(fs1!));
                DAEngine_release_filesystem(ref fs1);
            }

            return instance;
        }

        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        DAEngine_create_filesystem(file, ref fs, null);
        if (fs == null)
        {
            GameLog.Warning($"Lancer/cmn/MiscUtil.cpp(120) : *** WARNING: file ({file}) does not exist.");
            return instance;
        }

        MaterialLibEntry? lib = MaterialLib_LoadFrom(fs, file, true, -1);
        MaterialLibEntry?[] libList = new MaterialLibEntry?[5];
        int count = MaterialLib_LoadList(libs, libList, 5);

        int loadedArch = 0;
        bool ok = Archetype.Load(fs, ref loadedArch);
        if (!ok)
        {
            GameLog.Warning($"Lancer/cmn/MiscUtil.cpp(133) : *** WARNING: couldnt load archetype ({file}) .");
        }
        else
        {
            archetype = loadedArch;

            instance = EngineHost.Engine.CreateInstance(loadedArch, null);
            EngineHost.Engine.ReleaseArchetype(loadedArch);
            if (animations != null)
            {
                animations.set_scripts(EngineHost.Anim.CreateScriptSetArchetype(fs));
            }
        }

        DAEngine_release_filesystem(ref fs);

        if (ok && loaded != null)
        {
            loaded.Add(lib);
            for (int i = 0; i < count; i++)
            {
                loaded.Add(libList[i]);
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

    public static void LoadResourceStringCopy(ref string? copy, uint id)
    {
        string buffer = "";
        if (LoadResourceString(id, ref buffer, 1024) == 0)
        {
            GameLog.Error($"Lancer/cmn/MiscUtil.cpp(177) : *** ERROR: Failed to find string resource {id}\n");
        }

        malloc_wstrcpy(ref copy, buffer);
    }

    public static int LoadTextureLibrary(string? file)
    {
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        uint library = unchecked((uint)-1);
        DAEngine_create_filesystem(file, ref fs, "UTF");
        RenderHost.Textures!.LoadLibrary(fs, out library);
        DAEngine_release_filesystem(ref fs);
        return (int)library;
    }

    public static void ReleaseTextureLibrary(int library)
    {
        RenderHost.Textures!.FreeLibrary((uint)library);
    }

    public static int LoadMaterialLibrary(string? file)
    {
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        uint library = unchecked((uint)-1);
        DAEngine_create_filesystem(file, ref fs, null);
        RenderHost.Batcher.LoadLibrary(fs, out library);
        RenderHost.Batcher.VerifyLibrary(library, 0, 1.0f);
        RenderHost.Batcher.UpdateLibrary(library, 0.0f);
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
