using System;
using System.Collections.Generic;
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

    public void Read(UtfEntry? directory)
    {
        if ((directory is UtfEntry found ? FxFileReader.Open(found, Section) : null) is not FxFileReader file)
        {
            return;
        }
        try
        {
            float version = file.ReadSingle();
            int count = file.ReadInt32();
            for (int index = 0; index < count; index++)
            {
                if (file.ReadString() is not string className)
                {
                    return;
                }
                if (className == "FxColideField")
                {
                    className = "FxCollideField";
                }
                if (!FxNodeClasses.TryCreate(className, out FxNode? node))
                {
                    Log.Error($"Unable to create instance of node \"{className}\". Aborting node library load.\n");
                    return;
                }
                if (node == null)
                {
                    Log.Error($"Node class \"{className}\" is not an FxNode. Aborting node library load.\n");
                    return;
                }
                node.Initialize(renderer, className);
                FxNodeProperties properties = node.Properties;
                bool complete = ReadProperties(file, properties, version);
                string? name = properties.Name;
                if (string.IsNullOrEmpty(name))
                {
                    Log.Warning("This node has empty name. Alchemy give new name for this node.");
                    name = MakeUniqueName("unnamed");
                    properties.SetName(name);
                }
                Add(name, node);
                if (!complete)
                {
                    return;
                }
            }
        }
        catch (FxFileReader.EndOfDataException)
        {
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
                    number = Numbers.ParseInt(stem.AsSpan(mark + 1));
                    stem = stem[..mark];
                }
            }
            name = $"{stem}#{++number}{extension}";
        }
        return name;
    }

    private static bool ReadProperties(FxFileReader file, FxNodeProperties properties, float version)
    {
        try
        {
            for (ushort type = file.ReadUInt16(); type != 0; type = file.ReadUInt16())
            {
                FxPropertyKey key = (FxPropertyKey)file.ReadUInt32() switch
                {
                    FxPropertyKey.OldEmitterLodCurve => FxPropertyKey.EmitterLodCurve,
                    FxPropertyKey.OldBasicAppearanceLodCurve => FxPropertyKey.BasicAppearanceLodCurve,
                    FxPropertyKey hashed => hashed,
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
            return true;
        }
        catch (FxFileReader.EndOfDataException)
        {
            return false;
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
                if (file.ReadString() is string text)
                {
                    properties.SetString(key, text);
                }
                break;

            case FxPropertyType.RampSingleRamp:
            {
                FxRampSingleRamp ramp = properties.GetRampSingleRamp(key) ?? new FxRampSingleRamp();
                if (ReadCurveRamp(file, ramp, version, () => new FxRampSingle(), ReadRampSingle))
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
                if (ReadCurveRamp(file, ramp, version, () => new FxRampColor(), ReadRampColor))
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
                properties.SetBlend(key, new FxBlendPair((BlendFactor)file.ReadUInt32(), (BlendFactor)file.ReadUInt32()));
                break;

            case FxPropertyType.Int:
                properties.SetInt(key, file.ReadInt32());
                break;

            case FxPropertyType.Float:
                properties.SetFloat(key, file.ReadSingle());
                break;

            case FxPropertyType.Transform:
                ReadTransform(file, properties.GetTransform(key) ?? new FxAnimatedTransform(), version);
                break;

            default:
                Log.Error("Unknown type of property");
                break;
        }
    }

    private static bool ReadRampSingle(FxFileReader file, FxRampSingle curve)
    {
        curve.Clear();
        curve.Easing = (FxEasing)file.ReadByte();
        int count = file.ReadByte();
        for (int index = 0; index < count; index++)
        {
            float time = file.ReadSingle();
            curve.AddKey(time, file.ReadSingle());
        }
        return true;
    }

    private static bool ReadRampColor(FxFileReader file, FxRampColor curve)
    {
        curve.Clear();
        curve.Easing = (FxEasing)file.ReadByte();
        int count = file.ReadByte();
        for (int index = 0; index < count; index++)
        {
            float time = file.ReadSingle();
            float red = file.ReadSingle();
            float green = file.ReadSingle();
            curve.AddKey(time, red, green, file.ReadSingle());
        }
        return true;
    }

    private static bool ReadAnimatedSingle(FxFileReader file, FxAnimatedSingle curve)
    {
        curve.Clear();
        float defaultValue = file.ReadSingle();
        ushort extrapolation = file.ReadUInt16();
        ushort count = file.ReadUInt16();
        curve.DefaultValue = defaultValue;
        for (int index = 0; index < count; index++)
        {
            float time = file.ReadSingle();
            float value = file.ReadSingle();
            float slopeIn = file.ReadSingle();
            curve.AddKey(time, new FxAnimatedKey { Value = value, SlopeIn = slopeIn, SlopeOut = file.ReadSingle() });
        }
        if (!curve.SetExtrapolation(extrapolation) && extrapolation != 0)
        {
            Log.Warning("Failed to set non-zero loop type for animated single on load.\n");
            return false;
        }
        return true;
    }

    private static bool ReadCurveRamp<TCurve>(FxFileReader file, FxCurveRamp<TCurve> ramp, float version, Func<TCurve> makeCurve,
        Func<FxFileReader, TCurve, bool> readCurve) where TCurve : class
    {
        ramp.Clear();
        if (version == Version10)
        {
            TCurve curve = makeCurve();
            if (!readCurve(file, curve))
            {
                return false;
            }
            ramp.AddKey(0.0f, curve);
            return true;
        }
        if (version == Version11)
        {
            ramp.Easing = (FxEasing)file.ReadByte();
            int count = file.ReadByte();
            for (int index = 0; index < count; index++)
            {
                TCurve curve = makeCurve();
                float parameter = file.ReadSingle();
                if (!readCurve(file, curve))
                {
                    return false;
                }
                ramp.AddKey(parameter, curve);
            }
            return true;
        }
        Log.Error("Unknown version");
        return false;
    }

    private static void ReadTransform(FxFileReader file, FxAnimatedTransform transform, float version)
    {
        if ((file.ReadUInt32() >> 24 & HasChannelsFlag) != 0)
        {
            for (int channel = 0; channel < FxAnimatedTransform.ChannelCount; channel++)
            {
                if (!ReadCurveRamp(file, transform.GetChannel(channel), version, () => new FxAnimatedSingle(), ReadAnimatedSingle))
                {
                    return;
                }
            }
            transform.UpdateConstants();
        }
    }
}
