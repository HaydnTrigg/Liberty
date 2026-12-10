using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Liberty.Engine.Components;
using Liberty.Engine.Meshes;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

internal sealed class MaterialPattern
{
    private readonly Regex? regex;

    public MaterialPattern(string pattern)
    {
        Text = pattern;
        try
        {
            regex = new Regex(pattern, RegexOptions.ECMAScript | RegexOptions.CultureInvariant);
        }
        catch (ArgumentException)
        {
            regex = null;
        }
    }

    public string Text { get; }

    public bool Match(string? subject) => regex != null && subject != null && regex.IsMatch(subject);
}

public class MaterialLibrary
{
    public const uint MapByName = 0;

    public const uint MapByType = 1;

    public const uint DetailTextureOption = 0;

    public const uint AtmosphereOption = 1;

    public const uint EmissiveTextureOption = 2;

    public const uint HudAnimationOption = 4;

    public const uint InvalidLibrary = 0xFFFFFFFF;

    private const int TypeFileLength = 259;

    private sealed class Entry(IMaterial? material)
    {
        public IMaterial? Material = material;
        public int Holds = 1;
    }

    private sealed class Library
    {
        public string Name = "";
        public List<uint> Materials = [];
    }

    private readonly record struct MaterialMap(uint Type, MaterialPattern Pattern, string TypeName);

    private readonly SortedDictionary<uint, Entry> materials = [];
    private readonly SortedDictionary<uint, Library> libraries = [];
    private readonly List<MaterialMap> materialMaps = [];
    private readonly List<(bool Defined, uint Value)> globalOptions = [];
    private uint nextLibrary = 1;

    public MaterialLibrary(RenderPipeline pipeline, Func<TextureLibrary?> textures)
        : this(() => pipeline, textures)
    {
    }

    public MaterialLibrary(Func<RenderPipeline> pipeline, Func<TextureLibrary?> textures)
    {
        Services = new MaterialServices(pipeline, textures, this);
        for (int option = 0; option < 5; option++)
        {
            globalOptions.Add((false, 0xFFFFFFFF));
        }
    }

    public MaterialServices Services { get; }

    public virtual bool Initialize()
    {
        foreach (string line in ProfileFile.Dacom?.Section("MaterialMap")?.Lines ?? [])
        {
            int last = line.LastIndexOf('=');
            if (last < 0)
            {
                continue;
            }
            int first = line.IndexOf('=');
            uint mapType = MapByType;
            int patternStart = 0;
            if (first != last)
            {
                string keyword = TrimEnd(SkipBlanks(line[..(first + 1)]), "=; \t");
                mapType = string.Equals(keyword, "name", StringComparison.OrdinalIgnoreCase) ? MapByName : MapByType;
                patternStart = first + 1;
            }
            string pattern = TrimEnd(SkipBlanks(line[patternStart..(last + 1)]), "=; \t");
            string typeName = TrimEnd(SkipBlanks(line[(last + 1)..]), "; \t");
            AddMaterialMap(mapType, pattern, typeName);
        }
        return true;
    }

    internal static string SkipBlanks(string text) => text.TrimStart(' ', '\t');

    internal static string TrimEnd(string text, string trim) => text.TrimEnd(trim.ToCharArray());

    internal static string LowerName(string name)
    {
        Span<char> lowered = stackalloc char[Math.Min(name.Length, MeshFile.MaterialNameLength - 1)];
        for (int index = 0; index < lowered.Length; index++)
        {
            char character = name[index];
            lowered[index] = character is >= 'A' and <= 'Z' ? (char)(character + ('a' - 'A')) : character;
        }
        return new string(lowered);
    }

    internal static string CutName(string name) => name.Length < MeshFile.MaterialNameLength ? name : name[..(MeshFile.MaterialNameLength - 1)];

    protected virtual IMaterial? CreateMaterialEntry(string materialName, string typeName, bool useMaps)
    {
        uint crc = DacomCrc.Compute(materialName);
        string name = LowerName(materialName);
        string type = CutName(typeName);
        string resolved = (useMaps ? MatchMaterialMap(name, type) : null) ?? type;
        IMaterial? material = MaterialTypes.Create(resolved);
        if (material == null)
        {
            Log.Warning($"Unable to create material '{name}' ('{type}', '{resolved}')\n");
            return null;
        }
        return AddEntry(crc, name, material);
    }

    private protected IMaterial? AddEntry(uint crc, string name, IMaterial material)
    {
        if (!material.Initialize(Services))
        {
            return null;
        }
        material.SetName(name);
        materials[crc] = new Entry(material);
        return material;
    }

    public bool AddMaterialMap(uint mapType, string pattern, string typeName)
    {
        Log.Notice($"Adding material map: {(mapType == MapByType ? "Type" : "Name")}:{pattern}:{typeName}");
        materialMaps.Insert(0, new MaterialMap(mapType, new MaterialPattern(pattern), CutName(typeName)));
        return true;
    }

    public string? FindMaterialMap(uint mapType, string pattern)
    {
        foreach (MaterialMap map in materialMaps)
        {
            if (map.Type == mapType && string.Equals(map.Pattern.Text, pattern, StringComparison.Ordinal))
            {
                return map.TypeName;
            }
        }
        return null;
    }

    public string? MatchMaterialMap(string materialName, string materialType)
    {
        foreach (MaterialMap map in materialMaps)
        {
            bool matched = map.Type == MapByName ? map.Pattern.Match(materialName) : map.Type == MapByType && map.Pattern.Match(materialType);
            if (matched)
            {
                return map.TypeName;
            }
        }
        return null;
    }

    public bool RemoveMaterialMap(uint mapType, string pattern)
    {
        int index = materialMaps.FindIndex(map => map.Type == mapType && string.Equals(pattern, map.Pattern.Text, StringComparison.Ordinal));
        if (index < 0)
        {
            return false;
        }
        materialMaps.RemoveAt(index);
        return true;
    }

    private uint InsertLibrary(List<uint> contents)
    {
        uint id = nextLibrary++;
        libraries[id] = new Library { Materials = contents };
        return id;
    }

    public uint CreateLibrary() => InsertLibrary([]);

    public bool LoadLibrary(Liberty.Files.FileSystems.FileSystem? files, out uint libraryId)
    {
        if (files is not UtfFileSystem utf)
        {
            libraryId = InvalidLibrary;
            return false;
        }
        return LoadLibrary(utf.Archive, utf.CurrentEntry, true, out libraryId);
    }

    public bool LoadLibrary(UtfArchive archive, UtfEntry directory, bool gather, out uint libraryId)
    {
        libraryId = 0;
        if (MeshFile.Directory(directory, "Material library") is not UtfEntry library)
        {
            if (gather)
            {
                libraryId = InvalidLibrary;
            }
            return false;
        }

        List<uint> contents = [];
        foreach (UtfEntry child in archive.Children(library))
        {
            string childName = child.Name;
            if (childName.StartsWith('.') || !child.IsDirectory)
            {
                continue;
            }
            uint crc = DacomCrc.Compute(childName);
            if (materials.TryGetValue(crc, out Entry? entry))
            {
                if (gather)
                {
                    entry.Holds++;
                    contents.Add(crc);
                }
                continue;
            }
            if (ReadType(child) is not string type || CreateMaterialEntry(childName, type, true) is not IMaterial material)
            {
                continue;
            }
            if (!material.Load(archive, child))
            {
                Log.Notice($"Unable to load material '{childName}' as type '{type}'\n");
                RemoveMaterial(0, crc);
            }
            else
            {
                material.SetName(childName);
                if (gather)
                {
                    materials[crc].Holds++;
                    contents.Add(crc);
                }
            }
        }
        if (gather)
        {
            libraryId = InsertLibrary(contents);
        }
        return true;
    }

    private static string? ReadType(UtfEntry directory)
    {
        if (MeshFile.Read(directory, "Type") is not byte[] bytes)
        {
            return null;
        }
        int length = Math.Min(bytes.Length, TypeFileLength);
        int end = Array.IndexOf(bytes, (byte)0, 0, length);
        return Encoding.Latin1.GetString(bytes, 0, end < 0 ? length : end);
    }

    public bool FreeLibrary(uint libraryId)
    {
        if (libraryId == InvalidLibrary)
        {
            return false;
        }
        if (libraryId == 0)
        {
            List<uint> dropped = [];
            foreach ((uint crc, Entry entry) in materials)
            {
                if (entry.Holds <= 1)
                {
                    dropped.Add(crc);
                }
            }
            foreach (uint crc in dropped)
            {
                materials.Remove(crc);
            }
            return true;
        }
        if (!libraries.Remove(libraryId, out Library? library))
        {
            return false;
        }
        foreach (uint crc in library.Materials)
        {
            if (!materials.TryGetValue(crc, out Entry? entry))
            {
                continue;
            }
            if (entry.Holds > 1)
            {
                entry.Holds--;
            }
            if (entry.Holds <= 1)
            {
                materials.Remove(crc);
            }
        }
        return true;
    }

    private IEnumerable<IMaterial?> MaterialsOf(uint libraryId)
    {
        if (libraryId == 0)
        {
            foreach (Entry entry in materials.Values)
            {
                yield return entry.Material;
            }
        }
        else if (libraries.TryGetValue(libraryId, out Library? library))
        {
            foreach (uint crc in library.Materials)
            {
                if (materials.TryGetValue(crc, out Entry? entry))
                {
                    yield return entry.Material;
                }
            }
        }
    }

    public bool VerifyLibrary(uint libraryId, uint maxPasses, float maxDetailLevel)
    {
        if (libraryId == InvalidLibrary)
        {
            return false;
        }
        foreach (IMaterial? material in MaterialsOf(libraryId))
        {
            material?.Verify(maxPasses, maxDetailLevel);
        }
        return true;
    }

    public bool UpdateLibrary(uint libraryId, float seconds)
    {
        if (libraryId == InvalidLibrary)
        {
            return false;
        }
        foreach (IMaterial? material in MaterialsOf(libraryId))
        {
            material?.Update(seconds);
        }
        return true;
    }

    public bool SetLibraryName(uint libraryId, string? name)
    {
        if (libraryId == 0 || !libraries.TryGetValue(libraryId, out Library? library))
        {
            return false;
        }
        library.Name = name ?? "";
        return true;
    }

    public string? GetLibraryName(uint libraryId) => libraryId != 0 && libraries.TryGetValue(libraryId, out Library? library) ? library.Name : null;

    public IMaterial? CreateMaterial(string materialName, string typeName) =>
        materials.TryGetValue(DacomCrc.Compute(materialName), out Entry? entry) ? entry.Material : CreateMaterialEntry(materialName, typeName, true);

    public bool Contains(IMaterial material)
    {
        foreach (Entry entry in materials.Values)
        {
            if (entry.Material == material)
            {
                return true;
            }
        }
        return false;
    }

    public IMaterial? FindMaterial(uint crc) => materials.TryGetValue(crc, out Entry? entry) ? entry.Material : null;

    public bool AddMaterial(uint libraryId, uint crc, IMaterial material)
    {
        if (libraryId != 0)
        {
            if (!libraries.TryGetValue(libraryId, out Library? library))
            {
                return false;
            }
            library.Materials.Add(crc);
        }
        if (materials.TryGetValue(crc, out Entry? entry))
        {
            if (libraryId == 0)
            {
                return false;
            }
            entry.Holds++;
            return true;
        }
        materials[crc] = new Entry(material) { Holds = libraryId != 0 ? 2 : 1 };
        return true;
    }

    public bool RemoveMaterial(uint libraryId, uint crc)
    {
        bool result = true;
        materials.TryGetValue(crc, out Entry? entry);
        if (libraryId != 0)
        {
            if (!libraries.TryGetValue(libraryId, out Library? library))
            {
                result = false;
            }
            else if (library.Materials.Remove(crc) && entry != null && entry.Holds > 1)
            {
                entry.Holds--;
            }
        }
        else if (entry != null)
        {
            entry.Holds--;
            entry.Material = null;
        }
        if (entry != null && entry.Holds <= 1)
        {
            materials.Remove(crc);
        }
        return result;
    }

    public int LibraryCount => libraries.Count + 1;

    public uint GetLibrary(int number)
    {
        if ((uint)number >= (uint)LibraryCount)
        {
            return InvalidLibrary;
        }
        if (number == 0)
        {
            return 0;
        }
        foreach (uint id in libraries.Keys)
        {
            if (--number == 0)
            {
                return id;
            }
        }
        return InvalidLibrary;
    }

    public int GetMaterialCount(uint libraryId) =>
        libraryId == 0 ? materials.Count : libraries.TryGetValue(libraryId, out Library? library) ? library.Materials.Count : -1;

    public IMaterial? GetMaterial(uint libraryId, int number)
    {
        if (libraryId == 0)
        {
            if ((uint)number >= (uint)materials.Count)
            {
                return null;
            }
            foreach (Entry entry in materials.Values)
            {
                if (number-- == 0)
                {
                    return entry.Material;
                }
            }
            return null;
        }
        if (!libraries.TryGetValue(libraryId, out Library? library) || (uint)number >= (uint)library.Materials.Count)
        {
            return null;
        }
        return materials.TryGetValue(library.Materials[number], out Entry? found) ? found.Material : null;
    }

    public bool DefineGlobalOption(uint option, uint value)
    {
        while (globalOptions.Count <= option)
        {
            globalOptions.Add((false, 0xFFFFFFFF));
        }
        globalOptions[(int)option] = (true, value);
        return true;
    }

    public bool SetGlobalOption(uint option, uint value)
    {
        if (option >= globalOptions.Count)
        {
            return false;
        }
        globalOptions[(int)option] = (globalOptions[(int)option].Defined, value);
        return true;
    }

    public bool GetGlobalOption(uint option, out uint value)
    {
        value = option < globalOptions.Count ? globalOptions[(int)option].Value : 0;
        return option < globalOptions.Count;
    }

    public bool IsGlobalOptionSet(uint option) => globalOptions[(int)option].Value != 0;
}
