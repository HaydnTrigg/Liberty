using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Files.Ini;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal static class FxNodeClasses
{
    private static readonly Dictionary<string, Func<FxNode?>> Factories = new(StringComparer.Ordinal)
    {
        ["FxNodeLibrary"] = () => null,
        ["FxAnimatedTransform"] = () => null,
        ["FxAnimatedSingle"] = () => null,
        ["FxRampSingle"] = () => null,
        ["FxRampColor"] = () => null,
        ["FxAnimatedSingleRamp"] = () => null,
        ["FxRampSingleRamp"] = () => null,
        ["FxRampColorRamp"] = () => null,
        ["FxEffectArchetype"] = () => null,
        ["FxEffect"] = () => null,
        ["FxEffectLibrary"] = () => null,
        ["FxNodePropertySet"] = () => null,
        ["FxNode"] = () => new FxNode(),
        ["FxSphereEmitter"] = () => new FxSphereEmitter(),
        ["FxConeEmitter"] = () => new FxConeEmitter(),
        ["FxCubeEmitter"] = () => new FxCubeEmitter(),
        ["FxAirField"] = () => new FxAirField(),
        ["FxGravityField"] = () => new FxGravityField(),
        ["FxCollideField"] = () => new FxCollideField(),
        ["FxColideField"] = () => new FxCollideField(),
        ["FxRadialField"] = () => new FxRadialField(),
        ["FxTurbulenceField"] = () => new FxTurbulenceField(),
        ["FLDustField"] = () => new FLDustField(),
        ["FLBeamField"] = () => new FLBeamField(),
        ["FxBasicAppearance"] = () => new FxBasicAppearance(),
        ["FxParticleAppearance"] = () => new FxParticleAppearance(),
        ["FxRectAppearance"] = () => new FxRectAppearance(),
        ["FxPerpAppearance"] = () => new FxPerpAppearance(),
        ["FxMeshAppearance"] = () => new FxMeshAppearance(),
        ["FxOrientedAppearance"] = () => new FxOrientedAppearance(),
        ["FLDustAppearance"] = () => new FLDustAppearance(),
        ["FLBeamAppearance"] = () => new FLBeamAppearance(),
    };

    public static bool TryCreate(string className, out FxNode? node)
    {
        node = null;
        if (!Factories.TryGetValue(className, out Func<FxNode?>? factory))
        {
            return false;
        }
        node = factory();
        return true;
    }
}

public sealed class FxNodeLibrary(AlchemyRenderer renderer)
{
    private const string Section = "AlchemyNodeLibrary";
    private const float Version10 = 1.0f;
    private const float Version11 = 1.1f;

    private readonly Dictionary<uint, FxNode> nodes = [];

    public uint NameHash(string? name) => FxMath.Crc(name);

    public FxNode? GetNode(uint hash) => nodes.GetValueOrDefault(hash);

    public FxNode? CreateNode(uint hash) => nodes.TryGetValue(hash, out FxNode? node) ? node.Clone() : null;

    public void ClearNodes()
    {
        foreach (FxNode node in nodes.Values)
        {
            node.Release();
        }
        nodes.Clear();
    }

    public bool Add(string name, FxNode node)
    {
        uint key = NameHash(name);
        if (nodes.TryGetValue(key, out FxNode? existing))
        {
            if (existing.Name != name)
            {
                Log.Error("Different name generates same Hash value!!\n");
            }
            node.Release();
            return true;
        }
        node.Properties.SetName(name);
        nodes.Add(key, node);
        return true;
    }

    public bool Read(Liberty.Files.FileSystems.FileSystem? files) => files is UtfFileSystem utf && Read(utf.Archive, utf.CurrentEntry);

    public bool Read(UtfArchive archive, UtfEntry directory)
    {
        FxFileReader? file = FxFileReader.Open(archive, directory, Section);
        if (file == null || !file.ReadSingle(out float version) || !file.ReadInt32(out int count))
        {
            return false;
        }
        bool result = true;
        for (int index = 0; index < count; index++)
        {
            result = file.ReadString(out string className);
            if (!result)
            {
                break;
            }
            if (className == "FxColideField")
            {
                className = "FxCollideField";
            }
            if (!FxNodeClasses.TryCreate(className, out FxNode? node))
            {
                Log.Error($"Unable to create instance of node \"{className}\". Aborting node library load.\n");
                result = false;
                break;
            }
            if (node == null)
            {
                Log.Error($"DACOM class \"{className}\" does not implement IFxNode. Aborting node library load.\n");
                result = false;
                break;
            }
            node.Initialize(renderer, className);
            FxNodeProperties properties = node.Properties;
            ReadProperties(file, properties, version);
            string? name = properties.Name;
            if (string.IsNullOrEmpty(name))
            {
                Log.Warning("This node has empty name. Alchemy give new name for this node.");
                name = MakeUniqueName("unnamed");
                properties.SetName(name);
            }
            result = Add(name, node);
        }
        return result;
    }

    private string MakeUniqueName(string name)
    {
        string stem = "";
        string extension = "";
        int number = 0;
        while (nodes.ContainsKey(NameHash(name)))
        {
            if (number == 0)
            {
                int dot = name.LastIndexOf('.');
                stem = name[..Math.Min(dot >= 0 ? dot : name.Length, 211)];
                extension = dot >= 0 ? name[dot..Math.Min(name.Length, dot + 31)] : "";
                int mark = stem.LastIndexOf('#');
                if (mark >= 0)
                {
                    number = CNumbers.LegacyAtoi(Encoding.Latin1.GetBytes(stem[(mark + 1)..]));
                    stem = stem[..mark];
                }
            }
            name = $"{stem}#{++number}{extension}";
        }
        return name;
    }

    private static void ReadProperties(FxFileReader file, FxNodeProperties properties, float version)
    {
        while (file.ReadUInt16(out ushort type) && type != 0)
        {
            if (!file.ReadUInt32(out uint key))
            {
                break;
            }
            key = key switch
            {
                FxPropertyKeys.OldEmitterLodCurve => FxPropertyKeys.EmitterLodCurve,
                FxPropertyKeys.OldBasicAppLodCurve => FxPropertyKeys.BasicAppLodCurve,
                _ => key,
            };
            if (version == Version10)
            {
                type = (FxPropertyType)type switch
                {
                    FxPropertyType.RampSingle => (ushort)FxPropertyType.RampSingleRamp,
                    FxPropertyType.RampColor => (ushort)FxPropertyType.RampColorRamp,
                    FxPropertyType.AnimatedSingle => (ushort)FxPropertyType.AnimatedSingleRamp,
                    _ => type,
                };
            }
            ReadProperty(file, properties, key, type, version);
        }
    }

    private static void ReadProperty(FxFileReader file, FxNodeProperties properties, uint key, ushort type, float version)
    {
        switch ((FxPropertyType)(type & 0x7FFF))
        {
            case FxPropertyType.Bool:
                properties.SetBool(key, (type & 0x8000) != 0);
                break;

            case FxPropertyType.RampSingle:
                ReadRampSingle(file, new FxRampSingle());
                break;
            case FxPropertyType.RampColor:
                ReadRampColor(file, new FxRampColor());
                break;
            case FxPropertyType.AnimatedSingle:
                ReadAnimatedSingle(file, new FxAnimatedSingle());
                break;

            case FxPropertyType.String:
                if (file.ReadString(out string text))
                {
                    properties.SetString(key, text);
                }
                break;

            case FxPropertyType.RampSingleRamp:
            {
                FxRampSingleRamp ramp = properties.GetRampSingleRamp(key) ?? new FxRampSingleRamp();
                if (ReadCurveRamp(file, ramp, version, () => new FxRampSingle(), ReadRampSingle) >= 0)
                {
                    for (int index = 0; index < ramp.KeyCount; index++)
                    {
                        FxRampSingle curve = ramp.GetKeyCurve(index);
                        if (curve.KeyCount == 0)
                        {
                            curve.AddKey(0.0f, 0.0f);
                        }
                    }
                }
                break;
            }

            case FxPropertyType.RampColorRamp:
            {
                FxRampColorRamp ramp = properties.GetRampColorRamp(key) ?? new FxRampColorRamp();
                if (ReadCurveRamp(file, ramp, version, () => new FxRampColor(), ReadRampColor) >= 0)
                {
                    for (int index = 0; index < ramp.KeyCount; index++)
                    {
                        FxRampColor curve = ramp.GetKeyCurve(index);
                        if (curve.KeyCount == 0)
                        {
                            curve.AddKey(0.0f, 0.8f, 0.8f, 0.8f);
                        }
                    }
                }
                break;
            }

            case FxPropertyType.AnimatedSingleRamp:
                ReadCurveRamp(file, properties.GetAnimatedSingleRamp(key) ?? new FxAnimatedSingleRamp(), version, () => new FxAnimatedSingle(), ReadAnimatedSingle);
                break;

            case FxPropertyType.Blend:
                if (file.ReadUInt32(out uint source) & file.ReadUInt32(out uint destination))
                {
                    properties.SetBlend(key, new FxBlendPair(source, destination));
                }
                break;

            case FxPropertyType.Int:
                if (file.ReadInt32(out int integer))
                {
                    properties.SetInt(key, integer);
                }
                break;

            case FxPropertyType.Float:
                if (file.ReadSingle(out float number))
                {
                    properties.SetFloat(key, number);
                }
                break;

            case FxPropertyType.Transform:
                ReadTransform(file, properties.GetTransform(key) ?? new FxAnimatedTransform(), version);
                break;

            default:
                Log.Error("Unknown type of property");
                break;
        }
    }

    private static int ReadRampSingle(FxFileReader file, FxRampSingle curve)
    {
        curve.Clear();
        if (!file.ReadByte(out byte easing))
        {
            return -6;
        }
        curve.Easing = easing;
        if (!file.ReadByte(out byte count))
        {
            return -6;
        }
        for (int index = 0; index < count; index++)
        {
            if (!file.ReadSingle(out float time) || !file.ReadSingle(out float value))
            {
                return -6;
            }
            curve.AddKey(time, value);
        }
        return 0;
    }

    private static int ReadRampColor(FxFileReader file, FxRampColor curve)
    {
        curve.Clear();
        if (!file.ReadByte(out byte easing))
        {
            return -6;
        }
        curve.Easing = easing;
        if (!file.ReadByte(out byte count))
        {
            return -6;
        }
        Span<byte> rgb = stackalloc byte[12];
        for (int index = 0; index < count; index++)
        {
            if (!file.ReadSingle(out float time) || !file.Read(rgb))
            {
                return -6;
            }
            curve.AddKey(time, BitConverter.ToSingle(rgb), BitConverter.ToSingle(rgb[4..]), BitConverter.ToSingle(rgb[8..]));
        }
        return 0;
    }

    private static int ReadAnimatedSingle(FxFileReader file, FxAnimatedSingle curve)
    {
        curve.Clear();
        if (!file.ReadSingle(out float defaultValue) || !file.ReadUInt16(out ushort extrapolation) || !file.ReadUInt16(out ushort count))
        {
            return -6;
        }
        curve.DefaultValue = defaultValue;
        Span<byte> key = stackalloc byte[12];
        for (int index = 0; index < count; index++)
        {
            if (!file.ReadSingle(out float time) || !file.Read(key))
            {
                return -6;
            }
            curve.AddKey(time, new FxAnimatedKey
            {
                Value = BitConverter.ToSingle(key),
                SlopeIn = BitConverter.ToSingle(key[4..]),
                SlopeOut = BitConverter.ToSingle(key[8..]),
            });
        }
        if (!curve.SetExtrapolation(extrapolation) && extrapolation != 0)
        {
            Log.Warning("Failed to set non-zero loop type for animated single on load.\n");
            return -1;
        }
        return 0;
    }

    private static int ReadCurveRamp<TCurve>(FxFileReader file, FxCurveRamp<TCurve> ramp, float version, Func<TCurve> makeCurve,
        Func<FxFileReader, TCurve, int> readCurve) where TCurve : class
    {
        ramp.Clear();
        if (version == Version10)
        {
            TCurve curve = makeCurve();
            int result = readCurve(file, curve);
            if (result < 0)
            {
                return -6;
            }
            ramp.AddKey(0.0f, curve);
            return result;
        }
        if (version == Version11)
        {
            if (!file.ReadByte(out byte easing))
            {
                return -6;
            }
            ramp.Easing = easing;
            if (!file.ReadByte(out byte count))
            {
                return -6;
            }
            for (int index = 0; index < count; index++)
            {
                TCurve curve = makeCurve();
                if (!file.ReadSingle(out float parameter) || readCurve(file, curve) < 0)
                {
                    return -6;
                }
                ramp.AddKey(parameter, curve);
            }
            return 0;
        }
        Log.Error("Unknown version");
        return -1;
    }

    private static int ReadTransform(FxFileReader file, FxAnimatedTransform transform, float version)
    {
        Span<byte> header = stackalloc byte[4];
        if (!file.Read(header))
        {
            return -6;
        }
        if ((header[3] & 0x80) != 0)
        {
            for (int channel = 0; channel < 9; channel++)
            {
                if (ReadCurveRamp(file, transform.GetChannel(channel), version, () => new FxAnimatedSingle(), ReadAnimatedSingle) < 0)
                {
                    return -6;
                }
            }
            transform.UpdateConstantMask();
        }
        return 0;
    }
}
