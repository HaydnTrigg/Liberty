using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Engine.Meshes;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public sealed class MaterialLibrary
{
    private const int TypeFileLength = 259;

    private sealed class Entry(MaterialBase? material)
    {
        public MaterialBase? Material = material;
        public int Holds = 1;
    }

    private readonly record struct MaterialMap(MaterialMapType Type, MaterialPattern Pattern, string TypeName);

    private readonly SortedDictionary<uint, Entry> _materials = [];
    private readonly HashSet<MaterialSet> _libraries = [];
    private readonly List<MaterialMap> _materialMaps = [];

    public MaterialLibrary(RenderPipeline pipeline, TextureLibrary textures)
    {
        Services = new MaterialServices(pipeline, textures, this);
        Batcher = new MaterialBatcher(pipeline);
    }

    public MaterialServices Services { get; }

    public MaterialBatcher Batcher { get; }

    public bool DetailTexture { get; set; } = true;

    public bool Atmosphere { get; set; } = true;

    public bool EmissiveTexture { get; set; } = true;

    public bool HudAnimation { get; set; } = true;

    public void Initialize()
    {
        foreach (string line in ProfileFile.Dacom.Section("MaterialMap").Lines)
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
        Batcher.Initialize();
    }

    internal static string SkipBlanks(string text) => text.TrimStart(' ', '\t');

    internal static string TrimEnd(string text, string trim) => text.TrimEnd(trim.ToCharArray());

    internal static string LowerName(string name)
    {
        Span<char> lowered = new char[Math.Min(name.Length, TriangleMeshData.MaterialNameLength - 1)];
        for (int index = 0; index < lowered.Length; index++)
        {
            char character = name[index];
            lowered[index] = character is >= 'A' and <= 'Z' ? (char)(character + ('a' - 'A')) : character;
        }
        return new string(lowered);
    }

    internal static string CutName(string name) => name.Length < TriangleMeshData.MaterialNameLength ? name : name[..(TriangleMeshData.MaterialNameLength - 1)];

    private MaterialBase? CreateMaterialEntry(string materialName, string typeName)
    {
        string name = LowerName(materialName);
        string type = CutName(typeName);
        string resolved = MatchMaterialMap(name, type) ?? type;
        bool batched = Batcher.IsBatched(name, resolved);
        if (MaterialTypes.Create(resolved) is not MaterialBase material)
        {
            if (batched)
            {
                Log.Notice($"Batched material references invalid super type ({resolved})\n");
            }
            else
            {
                Log.Warning($"Unable to create material '{name}' ('{type}', '{resolved}')\n");
            }
            return null;
        }
        if (batched)
        {
            Batcher.Batch(material);
        }
        material.Initialize(Services);
        material.SetName(name);
        _materials[DacomCrc.Compute(materialName)] = new Entry(material);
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

    public MaterialSet LoadLibrary(UtfEntry? directory)
    {
        if (directory?.Directory("Material library") is not UtfEntry library)
        {
            return MaterialSet.None;
        }

        List<uint> contents = [];
        foreach (UtfEntry child in library.Children)
        {
            string childName = child.Name;
            if (childName.StartsWith('.') || !child.IsDirectory)
            {
                continue;
            }
            uint crc = DacomCrc.Compute(childName);
            if (_materials.TryGetValue(crc, out Entry? entry))
            {
                entry.Holds++;
                contents.Add(crc);
                continue;
            }
            if (ReadType(child) is not string type || CreateMaterialEntry(childName, type) is not MaterialBase material)
            {
                continue;
            }
            material.Load(child);
            material.SetName(childName);
            _materials[crc].Holds++;
            contents.Add(crc);
        }
        MaterialSet loaded = new(this, contents);
        _libraries.Add(loaded);
        return loaded;
    }

    private static string? ReadType(UtfEntry directory)
    {
        if (directory.ReadAll("Type") is not byte[] bytes)
        {
            return null;
        }
        int length = Math.Min(bytes.Length, TypeFileLength);
        int end = Array.IndexOf(bytes, (byte)0, 0, length);
        return Encoding.Latin1.GetString(bytes, 0, end < 0 ? length : end);
    }

    internal void Release(MaterialSet library)
    {
        if (!_libraries.Remove(library))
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

    private IEnumerable<MaterialBase?> MaterialsOf(MaterialSet library)
    {
        if (!_libraries.Contains(library))
        {
            yield break;
        }
        foreach (uint crc in library.Materials)
        {
            if (_materials.TryGetValue(crc, out Entry? entry))
            {
                yield return entry.Material;
            }
        }
    }

    public void VerifyLibrary(MaterialSet library)
    {
        foreach (MaterialBase? material in MaterialsOf(library))
        {
            material?.Verify();
        }
    }

    public void UpdateLibrary(MaterialSet library, float seconds)
    {
        foreach (MaterialBase? material in MaterialsOf(library))
        {
            material?.Update(seconds);
        }
    }

    public void UpdateMaterials(float seconds)
    {
        foreach (Entry entry in _materials.Values)
        {
            entry.Material?.Update(seconds);
        }
    }

    public MaterialBase? CreateMaterial(string materialName, string typeName) =>
        _materials.TryGetValue(DacomCrc.Compute(materialName), out Entry? entry) ? entry.Material : CreateMaterialEntry(materialName, typeName);

    public MaterialBase? FindMaterial(uint crc) => _materials.TryGetValue(crc, out Entry? entry) ? entry.Material : null;

    public void RemoveMaterial(uint crc)
    {
        if (!_materials.TryGetValue(crc, out Entry? entry))
        {
            return;
        }
        entry.Holds--;
        entry.Material = null;
        if (entry.Holds <= 1)
        {
            _materials.Remove(crc);
        }
    }

    public int MaterialCount => _materials.Count;

    public MaterialBase? GetMaterial(int number)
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
}
