using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Files.Ini;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class FxNodeLibrary(AlchemyRenderer renderer)
{
    private const string Section = "AlchemyNodeLibrary";

    private const int BoolValueBit = 0x8000;

    private const int PropertyTypeMask = 0x7FFF;

    private const int HasChannelsFlag = 0x80;

    private const int MaxStemLength = 211;

    private const int MaxExtensionLength = 31;

    private const float Version10 = 1.0f;
    private const float Version11 = 1.1f;

    private readonly Dictionary<uint, FxNode> _nodes = [];

    public uint NameHash(string? name) => FxMath.Crc(name);

    public FxNode? CreateNode(uint hash) => _nodes.TryGetValue(hash, out FxNode? node) ? node.Clone() : null;

    public void ClearNodes()
    {
        foreach (FxNode node in _nodes.Values)
        {
            node.Release();
        }
        _nodes.Clear();
    }

    public bool Add(string name, FxNode node)
    {
        uint key = NameHash(name);
        if (_nodes.TryGetValue(key, out FxNode? existing))
        {
            if (existing.Name != name)
            {
                Log.Error("Different name generates same Hash value!!\n");
            }
            node.Release();
            return true;
        }
        node.Properties.SetName(name);
        _nodes.Add(key, node);
        return true;
    }

    public void Read(Liberty.Files.FileSystems.FileSystem? files)
    {
        if (files is UtfFileSystem utf)
        {
            Read(utf.Archive, utf.CurrentEntry);
        }
    }

    public void Read(UtfArchive archive, UtfEntry directory)
    {
        FxFileReader? file = FxFileReader.Open(archive, directory, Section);
        if (file == null || !file.ReadSingle(out float version) || !file.ReadInt32(out int count))
        {
            return;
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
                Log.Error($"Node class \"{className}\" is not an FxNode. Aborting node library load.\n");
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
    }

    private string MakeUniqueName(string name)
    {
        string stem = "";
        string extension = "";
        int number = 0;
        while (_nodes.ContainsKey(NameHash(name)))
        {
            if (number == 0)
            {
                int dot = name.LastIndexOf('.');
                stem = name[..Math.Min(dot >= 0 ? dot : name.Length, MaxStemLength)];
                extension = dot >= 0 ? name[dot..Math.Min(name.Length, dot + MaxExtensionLength)] : "";
                int mark = stem.LastIndexOf('#');
                if (mark >= 0)
                {
                    number = Numbers.ParseInt(Encoding.Latin1.GetBytes(stem[(mark + 1)..]));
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
            if (!file.ReadUInt32(out uint hash))
            {
                break;
            }
            FxPropertyKey key = (FxPropertyKey)hash switch
            {
                FxPropertyKey.OldEmitterLodCurve => FxPropertyKey.EmitterLodCurve,
                FxPropertyKey.OldBasicAppearanceLodCurve => FxPropertyKey.BasicAppearanceLodCurve,
                _ => (FxPropertyKey)hash,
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

    private static void ReadProperty(FxFileReader file, FxNodeProperties properties, FxPropertyKey key, ushort type, float version)
    {
        switch ((FxPropertyType)(type & PropertyTypeMask))
        {
            case FxPropertyType.Bool:
                properties.SetBool(key, (type & BoolValueBit) != 0);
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
                    properties.SetBlend(key, new FxBlendPair((BlendFactor)source, (BlendFactor)destination));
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

    private static GraphicsResult ReadRampSingle(FxFileReader file, FxRampSingle curve)
    {
        curve.Clear();
        if (!file.ReadByte(out byte easing))
        {
            return GraphicsResult.FileError;
        }
        curve.Easing = (FxEasing)easing;
        if (!file.ReadByte(out byte count))
        {
            return GraphicsResult.FileError;
        }
        for (int index = 0; index < count; index++)
        {
            if (!file.ReadSingle(out float time) || !file.ReadSingle(out float value))
            {
                return GraphicsResult.FileError;
            }
            curve.AddKey(time, value);
        }
        return GraphicsResult.Ok;
    }

    private static GraphicsResult ReadRampColor(FxFileReader file, FxRampColor curve)
    {
        curve.Clear();
        if (!file.ReadByte(out byte easing))
        {
            return GraphicsResult.FileError;
        }
        curve.Easing = (FxEasing)easing;
        if (!file.ReadByte(out byte count))
        {
            return GraphicsResult.FileError;
        }
        Span<byte> rgb = new byte[12];
        for (int index = 0; index < count; index++)
        {
            if (!file.ReadSingle(out float time) || !file.Read(rgb))
            {
                return GraphicsResult.FileError;
            }
            curve.AddKey(time, BitConverter.ToSingle(rgb), BitConverter.ToSingle(rgb[4..]), BitConverter.ToSingle(rgb[8..]));
        }
        return GraphicsResult.Ok;
    }

    private static GraphicsResult ReadAnimatedSingle(FxFileReader file, FxAnimatedSingle curve)
    {
        curve.Clear();
        if (!file.ReadSingle(out float defaultValue) || !file.ReadUInt16(out ushort extrapolation) || !file.ReadUInt16(out ushort count))
        {
            return GraphicsResult.FileError;
        }
        curve.DefaultValue = defaultValue;
        Span<byte> key = new byte[12];
        for (int index = 0; index < count; index++)
        {
            if (!file.ReadSingle(out float time) || !file.Read(key))
            {
                return GraphicsResult.FileError;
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
            return GraphicsResult.Failed;
        }
        return GraphicsResult.Ok;
    }

    private static GraphicsResult ReadCurveRamp<TCurve>(FxFileReader file, FxCurveRamp<TCurve> ramp, float version, Func<TCurve> makeCurve,
        Func<FxFileReader, TCurve, GraphicsResult> readCurve) where TCurve : class
    {
        ramp.Clear();
        if (version == Version10)
        {
            TCurve curve = makeCurve();
            GraphicsResult result = readCurve(file, curve);
            if (result < 0)
            {
                return GraphicsResult.FileError;
            }
            ramp.AddKey(0.0f, curve);
            return result;
        }
        if (version == Version11)
        {
            if (!file.ReadByte(out byte easing))
            {
                return GraphicsResult.FileError;
            }
            ramp.Easing = (FxEasing)easing;
            if (!file.ReadByte(out byte count))
            {
                return GraphicsResult.FileError;
            }
            for (int index = 0; index < count; index++)
            {
                TCurve curve = makeCurve();
                if (!file.ReadSingle(out float parameter) || readCurve(file, curve) < 0)
                {
                    return GraphicsResult.FileError;
                }
                ramp.AddKey(parameter, curve);
            }
            return GraphicsResult.Ok;
        }
        Log.Error("Unknown version");
        return GraphicsResult.Failed;
    }

    private static void ReadTransform(FxFileReader file, FxAnimatedTransform transform, float version)
    {
        Span<byte> header = new byte[4];
        if (!file.Read(header))
        {
            return;
        }
        if ((header[3] & HasChannelsFlag) != 0)
        {
            for (int channel = 0; channel < FxAnimatedTransform.ChannelCount; channel++)
            {
                if (ReadCurveRamp(file, transform.GetChannel(channel), version, () => new FxAnimatedSingle(), ReadAnimatedSingle) < 0)
                {
                    return;
                }
            }
            transform.UpdateConstants();
        }
    }
}
