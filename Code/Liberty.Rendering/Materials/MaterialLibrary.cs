using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Engine.Components;
using Liberty.Engine.Meshes;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public class MaterialLibrary
{
    public const uint InvalidLibrary = 0xFFFFFFFF;

    private const int TypeFileLength = 259;

    private const int InitialOptionCount = (int)GlobalMaterialOption.HudAnimation + 1;

    private sealed class Entry(IMaterial? material)
    {
        public IMaterial? Material = material;
        public int Holds = 1;
    }

    private sealed class Library
    {
        public List<uint> Materials = [];
    }

    private readonly record struct MaterialMap(MaterialMapType Type, MaterialPattern Pattern, string TypeName);

    private readonly SortedDictionary<uint, Entry> _materials = [];
    private readonly SortedDictionary<uint, Library> _libraries = [];
    private readonly List<MaterialMap> _materialMaps = [];
    private readonly List<(bool Defined, uint Value)> _globalOptions = [];
    private uint _nextLibrary = 1;

    public MaterialLibrary(Func<RenderPipeline> pipeline, Func<TextureLibrary?> textures)
    {
        Services = new MaterialServices(pipeline, textures, this);
        for (int option = 0; option < InitialOptionCount; option++)
        {
            _globalOptions.Add((false, 0xFFFFFFFF));
        }
    }

    public MaterialServices Services { get; }

    public virtual void Initialize()
    {
        foreach (string line in ProfileFile.Dacom?.Section("MaterialMap")?.Lines ?? [])
        {
            int last = line.LastIndexOf('=');
            if (last < 0)
            {
                continue;
            }
            int first = line.IndexOf('=');
            MaterialMapType mapType = MaterialMapType.Type;
            int patternStart = 0;
            if (first != last)
            {
                string keyword = TrimEnd(SkipBlanks(line[..(first + 1)]), "=; \t");
                mapType = string.Equals(keyword, "name", StringComparison.OrdinalIgnoreCase) ? MaterialMapType.Name : MaterialMapType.Type;
                patternStart = first + 1;
            }
            string pattern = TrimEnd(SkipBlanks(line[patternStart..(last + 1)]), "=; \t");
            string typeName = TrimEnd(SkipBlanks(line[(last + 1)..]), "; \t");
            AddMaterialMap(mapType, pattern, typeName);
        }
    }

    internal static string SkipBlanks(string text) => text.TrimStart(' ', '\t');

    internal static string TrimEnd(string text, string trim) => text.TrimEnd(trim.ToCharArray());

    internal static string LowerName(string name)
    {
        Span<char> lowered = new char[Math.Min(name.Length, MeshFile.MaterialNameLength - 1)];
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
        _materials[crc] = new Entry(material);
        return material;
    }

    public void AddMaterialMap(MaterialMapType mapType, string pattern, string typeName)
    {
        Log.Notice($"Adding material map: {(mapType == MaterialMapType.Type ? "Type" : "Name")}:{pattern}:{typeName}");
        _materialMaps.Insert(0, new MaterialMap(mapType, new MaterialPattern(pattern), CutName(typeName)));
    }

    public string? MatchMaterialMap(string materialName, string materialType)
    {
        foreach (MaterialMap map in _materialMaps)
        {
            bool matched = map.Type == MaterialMapType.Name ? map.Pattern.Match(materialName) : map.Type == MaterialMapType.Type && map.Pattern.Match(materialType);
            if (matched)
            {
                return map.TypeName;
            }
        }
        return null;
    }

    private uint InsertLibrary(List<uint> contents)
    {
        uint id = _nextLibrary++;
        _libraries[id] = new Library { Materials = contents };
        return id;
    }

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
            if (_materials.TryGetValue(crc, out Entry? entry))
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
                    _materials[crc].Holds++;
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

    public void FreeLibrary(uint libraryId)
    {
        if (libraryId == InvalidLibrary)
        {
            return;
        }
        if (libraryId == 0)
        {
            List<uint> dropped = [];
            foreach ((uint crc, Entry entry) in _materials)
            {
                if (entry.Holds <= 1)
                {
                    dropped.Add(crc);
                }
            }
            foreach (uint crc in dropped)
            {
                _materials.Remove(crc);
            }
            return;
        }
        if (!_libraries.Remove(libraryId, out Library? library))
        {
            return;
        }
        foreach (uint crc in library.Materials)
        {
            if (!_materials.TryGetValue(crc, out Entry? entry))
            {
                continue;
            }
            if (entry.Holds > 1)
            {
                entry.Holds--;
            }
            if (entry.Holds <= 1)
            {
                _materials.Remove(crc);
            }
        }
    }

    private IEnumerable<IMaterial?> MaterialsOf(uint libraryId)
    {
        if (libraryId == 0)
        {
            foreach (Entry entry in _materials.Values)
            {
                yield return entry.Material;
            }
        }
        else if (_libraries.TryGetValue(libraryId, out Library? library))
        {
            foreach (uint crc in library.Materials)
            {
                if (_materials.TryGetValue(crc, out Entry? entry))
                {
                    yield return entry.Material;
                }
            }
        }
    }

    public void VerifyLibrary(uint libraryId, uint maxPasses, float maxDetailLevel)
    {
        if (libraryId == InvalidLibrary)
        {
            return;
        }
        foreach (IMaterial? material in MaterialsOf(libraryId))
        {
            material?.Verify(maxPasses, maxDetailLevel);
        }
    }

    public void UpdateLibrary(uint libraryId, float seconds)
    {
        if (libraryId == InvalidLibrary)
        {
            return;
        }
        foreach (IMaterial? material in MaterialsOf(libraryId))
        {
            material?.Update(seconds);
        }
    }

    public IMaterial? CreateMaterial(string materialName, string typeName) =>
        _materials.TryGetValue(DacomCrc.Compute(materialName), out Entry? entry) ? entry.Material : CreateMaterialEntry(materialName, typeName, true);

    public IMaterial? FindMaterial(uint crc) => _materials.TryGetValue(crc, out Entry? entry) ? entry.Material : null;

    public void RemoveMaterial(uint libraryId, uint crc)
    {
        _materials.TryGetValue(crc, out Entry? entry);
        if (libraryId != 0)
        {
            if (_libraries.TryGetValue(libraryId, out Library? library) && library.Materials.Remove(crc) && entry != null && entry.Holds > 1)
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
            _materials.Remove(crc);
        }
    }

    public int GetMaterialCount(uint libraryId) =>
        libraryId == 0 ? _materials.Count : _libraries.TryGetValue(libraryId, out Library? library) ? library.Materials.Count : -1;

    public IMaterial? GetMaterial(uint libraryId, int number)
    {
        if (libraryId == 0)
        {
            if ((uint)number >= (uint)_materials.Count)
            {
                return null;
            }
            foreach (Entry entry in _materials.Values)
            {
                if (number-- == 0)
                {
                    return entry.Material;
                }
            }
            return null;
        }
        if (!_libraries.TryGetValue(libraryId, out Library? library) || (uint)number >= (uint)library.Materials.Count)
        {
            return null;
        }
        return _materials.TryGetValue(library.Materials[number], out Entry? found) ? found.Material : null;
    }

    public void DefineGlobalOption(GlobalMaterialOption option, uint value)
    {
        while (_globalOptions.Count <= (uint)option)
        {
            _globalOptions.Add((false, 0xFFFFFFFF));
        }
        _globalOptions[(int)option] = (true, value);
    }

    public void SetGlobalOption(GlobalMaterialOption option, uint value)
    {
        if ((uint)option >= _globalOptions.Count)
        {
            return;
        }
        _globalOptions[(int)option] = (_globalOptions[(int)option].Defined, value);
    }

    public bool GetGlobalOption(GlobalMaterialOption option, out uint value)
    {
        value = (uint)option < _globalOptions.Count ? _globalOptions[(int)option].Value : 0;
        return (uint)option < _globalOptions.Count;
    }

    public bool IsGlobalOptionSet(GlobalMaterialOption option) => _globalOptions[(int)option].Value != 0;
}
