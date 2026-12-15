using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public static class ThornReader
{
    private const ThornEventType OldEventStart = (ThornEventType)23;

    private const uint ReferenceEntityFlag = 0x01;
    private const uint LitAmbientEntityFlag = 0x02;
    private const uint LitDynamicEntityFlag = 0x04;
    private const uint SpatialSoundEntityFlag = 0x02;

    private const uint UseScriptDurationFlag = 0x01;
    private const uint LoopMotionFlag = 0x02;
    private const uint SpatialSoundFlag = 0x02;
    private const uint LoopSoundFlag = 0x08;
    private const uint UpdatePositionFlag = 0x02;
    private const uint UpdateOrientationFlag = 0x04;
    private const uint LookAtEntityFlag = 0x08;
    private const uint QuaternionOrientationFlag = 0x10;
    private const uint EntityRelativeFlag = 0x20;
    private const uint ParentChildFlag = 0x40;
    private const uint OrientationRelativeFlag = 0x80;

    private static readonly string[] s_cameraPropertyNames = ["fovh", "aspect", "near", "far"];

    private static readonly string[] s_lightPropertyNames =
        ["color", "direction", "range", "cutoff", "on", "infinite", "atten", "theta", "type", "specular", "ambient", "diffuse"];

    private static readonly string[] s_fogPropertyNames = ["fogon", "fogtable", "fogcolor", "fogmode", "fogstart", "fogend", "fogdensity"];

    private static readonly string[] s_reverbPropertyNames = ["env", "vol", "decay", "damping"];

    private static readonly string[] s_eventTypeNames =
    [
        "UNDEFINED", "USER_EVENT", "SET_MONITOR", "START_SOUND", "START_LIGHT_PROPERTY_ANIM", "START_CAMERA_PROPERTY_ANIM",
        "START_SPATIAL_PROPERTY_ANIM", "START_IK", "START_PATH_MOTION", "ATTACH_ENTITY", "CONNECT_ENTITY", "START_MOTION", "USER",
        "START_PSYS", "START_PSYS_PROPERTY_ANIM", "START_AUDIO_PROPERTY_ANIM", "START_FOG_PROPERTY_ANIM", "START_REVERB_PROP_ANIM",
        "START_FLR_HEIGHT_ANIM", "SUBTITLE",
    ];

    private static readonly Dictionary<string, int> s_entityIndex = new(StringComparer.Ordinal);

    public static bool Read(ThnTable globals, ThornPlayer player, out uint duration)
    {
        duration = 0;
        ThnValue entities = globals["entities"];
        if (!IsTable(entities))
        {
            return false;
        }
        int entityCount = CountTables(entities);
        ThnValue events = globals["events"];
        int eventCount = IsTable(events) ? CountTables(events) : 0;
        duration = ToUInt32(globals["duration"].Number * 1000.0);

        Parser parser = new(player);
        if (entityCount != 0)
        {
            ForEach(entities, parser.ReadEntity);
        }
        if (eventCount != 0)
        {
            ForEach(events, parser.ReadEvent);
        }
        return true;
    }

    private static ThnValue ValueOf(ThnValue table, string name) => table.Table is ThnTable found ? found[name] : default;

    private static ThnValue ValueOf(ThnValue table, uint index) => table.Table is ThnTable found ? found[(double)index] : default;

    private static bool IsTable(ThnValue value) => value.Kind == ThnKind.Table;

    private static bool IsString(ThnValue value) => value.Kind is ThnKind.String or ThnKind.Number;

    private static string? ToText(ThnValue value) => value.Kind == ThnKind.Number ? Numbers.FormatG(value.Number, 16, 2) : value.String;

    private static int ToInt32(double number) => Numbers.TruncateToInt(number);

    private static uint ToUInt32(double number) => unchecked((uint)Numbers.TruncateToInt(number));

    private static int CountTables(ThnValue table)
    {
        int count = 0;
        ForEach(table, (_, value) => count += IsTable(value) ? 1 : 0);
        return count;
    }

    private static void ForEach(ThnValue table, Action<ThnValue, ThnValue> function)
    {
        if (table.Table is ThnTable found)
        {
            for (int index = 0; index < found.Count; index++)
            {
                function(found.KeyAt(index), found.ValueAt(index));
            }
        }
    }

    private static bool Find(ThnValue table, string name, out double number)
    {
        ThnValue entry = ValueOf(table, name);
        number = entry.Number;
        return !entry.IsNil;
    }

    private static bool GetValue(ref float value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? (float)number : value;
        return found;
    }

    private static bool GetValue(ref uint value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? ToUInt32(number) : value;
        return found;
    }

    private static bool GetValue(ref EaxEnvironment value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? (EaxEnvironment)ToUInt32(number) : value;
        return found;
    }

    private static bool GetValue(ref int value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? ToInt32(number) : value;
        return found;
    }

    private static bool GetValue(ref bool value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? number != 0 : value;
        return found;
    }

    private static void GetValue(ref byte value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? unchecked((byte)ToInt32(number)) : value;
    }

    private static void GetValue(ref sbyte value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? unchecked((sbyte)ToInt32(number)) : value;
    }

    private static bool GetValue(ref LightType value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? (LightType)ToInt32(number) : value;
        return found;
    }

    private static bool GetValue(ref ThornTargetType value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? (ThornTargetType)ToUInt32(number) : value;
        return found;
    }

    private static bool GetValue(ref FogMode value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? (FogMode)ToUInt32(number) : value;
        return found;
    }

    private static Axis GetAxis(ThnValue table, string name, Axis defaultValue) =>
        Find(table, name, out double number) ? (Axis)ToUInt32(number) : defaultValue;

    private static Vector GetVector(ThnValue table)
    {
        for (uint component = 1; component <= 3; component++)
        {
            if (ValueOf(table, component).IsNil)
            {
                return default;
            }
        }
        return new Vector((float)ValueOf(table, 1).Number, (float)ValueOf(table, 2).Number, (float)ValueOf(table, 3).Number);
    }

    private static Quaternion GetQuaternion(ThnValue table)
    {
        for (uint component = 1; component <= 4; component++)
        {
            if (ValueOf(table, component).IsNil)
            {
                return default;
            }
        }
        return new Quaternion((float)ValueOf(table, 1).Number, (float)ValueOf(table, 2).Number, (float)ValueOf(table, 3).Number,
            (float)ValueOf(table, 4).Number);
    }

    private static LightRgb GetColor(ThnValue table)
    {
        Vector channels = GetVector(table);
        return new LightRgb { R = FloatConversion.DoubleToInt(channels.X), G = FloatConversion.DoubleToInt(channels.Y), B = FloatConversion.DoubleToInt(channels.Z) };
    }

    private static void GetOrientation(ref Matrix3 orientation, ThnValue table)
    {
        ThnValue row = ValueOf(table, 1);
        if (!row.IsNil)
        {
            orientation.SetI(GetVector(row));
        }
        row = ValueOf(table, 2);
        if (!row.IsNil)
        {
            orientation.SetJ(GetVector(row));
        }
        row = ValueOf(table, 3);
        if (!row.IsNil)
        {
            orientation.SetK(GetVector(row));
        }
    }

    private static string? GetString(ThnValue table, string name)
    {
        ThnValue entry = ValueOf(table, name);
        return entry.IsNil ? null : ToText(entry);
    }

    private static PropertySet<FogPropertyIndex> ReadFogProperties(ThnValue table, ref ThornFogProperties properties)
    {
        PropertySet<FogPropertyIndex> given = default;
        if (GetValue(ref properties.FogOn, table, s_fogPropertyNames[(int)FogPropertyIndex.IsOn]))
        {
            given.Add(FogPropertyIndex.IsOn);
        }
        if (GetValue(ref properties.FogTable, table, s_fogPropertyNames[(int)FogPropertyIndex.Table]))
        {
            given.Add(FogPropertyIndex.Table);
        }
        ThnValue value = ValueOf(table, s_fogPropertyNames[(int)FogPropertyIndex.Color]);
        if (!value.IsNil)
        {
            properties.FogColor = GetColor(value);
            given.Add(FogPropertyIndex.Color);
        }
        if (GetValue(ref properties.FogMode, table, s_fogPropertyNames[(int)FogPropertyIndex.Mode]))
        {
            given.Add(FogPropertyIndex.Mode);
        }
        if (GetValue(ref properties.FogStart, table, s_fogPropertyNames[(int)FogPropertyIndex.Start]))
        {
            given.Add(FogPropertyIndex.Start);
        }
        if (GetValue(ref properties.FogEnd, table, s_fogPropertyNames[(int)FogPropertyIndex.End]))
        {
            given.Add(FogPropertyIndex.End);
        }
        if (GetValue(ref properties.FogDensity, table, s_fogPropertyNames[(int)FogPropertyIndex.Density]))
        {
            given.Add(FogPropertyIndex.Density);
        }
        return given;
    }

    private static bool ReadLightColor(ThnValue table, LightPropertyIndex property, ref D3DColorValue color)
    {
        ThnValue value = ValueOf(table, s_lightPropertyNames[(int)property]);
        if (value.IsNil)
        {
            return false;
        }
        Vector channels = GetVector(value);
        color.R = channels.X;
        color.G = channels.Y;
        color.B = channels.Z;
        color.A = 1.0f;
        return true;
    }

    private static PropertySet<LightPropertyIndex> ReadLightProperties(ThnValue table, ref ThornLightProperties properties)
    {
        ref D3DLight light = ref properties.D3DLight;
        PropertySet<LightPropertyIndex> given = default;

        if (GetValue(ref properties.IsOn, table, s_lightPropertyNames[(int)LightPropertyIndex.IsOn]))
        {
            given.Add(LightPropertyIndex.IsOn);
        }
        if (GetValue(ref properties.Infinite, table, s_lightPropertyNames[(int)LightPropertyIndex.Infinite]))
        {
            given.Add(LightPropertyIndex.Infinite);
        }

        ThnValue value = ValueOf(table, s_lightPropertyNames[(int)LightPropertyIndex.Color]);
        if (!value.IsNil)
        {
            properties.Color = GetColor(value);
            given.Add(LightPropertyIndex.Color);
        }

        if (ReadLightColor(table, LightPropertyIndex.Diffuse, ref light.Diffuse))
        {
            given.Add(LightPropertyIndex.Diffuse);
        }
        if (ReadLightColor(table, LightPropertyIndex.Specular, ref light.Specular))
        {
            given.Add(LightPropertyIndex.Specular);
        }
        if (ReadLightColor(table, LightPropertyIndex.Ambient, ref light.Ambient))
        {
            given.Add(LightPropertyIndex.Ambient);
        }

        value = ValueOf(table, s_lightPropertyNames[(int)LightPropertyIndex.Direction]);
        if (!value.IsNil)
        {
            properties.Direction = GetVector(value);
            given.Add(LightPropertyIndex.Direction);
        }

        value = ValueOf(table, s_lightPropertyNames[(int)LightPropertyIndex.Attenuation]);
        if (!value.IsNil)
        {
            Vector attenuation = GetVector(value);
            light.ConstantAttenuation = attenuation.X;
            light.LinearAttenuation = attenuation.Y;
            light.QuadraticAttenuation = attenuation.Z;
            given.Add(LightPropertyIndex.Attenuation);
        }

        if (GetValue(ref light.Type, table, s_lightPropertyNames[(int)LightPropertyIndex.Type]))
        {
            given.Add(LightPropertyIndex.Type);
        }
        if (GetValue(ref properties.Range, table, s_lightPropertyNames[(int)LightPropertyIndex.Range]))
        {
            light.Range = properties.Range;
            given.Add(LightPropertyIndex.Range);
        }
        if (GetValue(ref properties.Cutoff, table, s_lightPropertyNames[(int)LightPropertyIndex.Cutoff]))
        {
            light.Phi = properties.Cutoff * MathConstants.DegreesToRadians;
            given.Add(LightPropertyIndex.Cutoff);
        }
        if (GetValue(ref light.Theta, table, s_lightPropertyNames[(int)LightPropertyIndex.Theta]))
        {
            light.Theta *= MathConstants.DegreesToRadians;
            given.Add(LightPropertyIndex.Theta);
        }
        return given;
    }

    private static void ConvertLightProperties(ThornLightPropertyAnimationEvent light)
    {
        ref D3DLight d3dLight = ref light.TargetProperties.D3DLight;

        if (light.AnimatedProperties.Contains(LightPropertyIndex.Color))
        {
            d3dLight.Diffuse.R = light.TargetProperties.Color.R * (1.0f / 255.0f);
            d3dLight.Diffuse.G = light.TargetProperties.Color.G * (1.0f / 255.0f);
            d3dLight.Diffuse.B = light.TargetProperties.Color.B * (1.0f / 255.0f);
            d3dLight.Diffuse.A = 1.0f;
            light.AnimatedProperties.Add(LightPropertyIndex.Diffuse);
        }

        if (light.AnimatedProperties.Contains(LightPropertyIndex.Infinite))
        {
            d3dLight.Type = light.TargetProperties.Infinite ? LightType.Directional : LightType.Spot;
            light.AnimatedProperties.Remove(LightPropertyIndex.Infinite);
            light.AnimatedProperties.Add(LightPropertyIndex.Type);
        }

        if (light.AnimatedProperties.Contains(LightPropertyIndex.Cutoff) && d3dLight.Phi < 0)
        {
            d3dLight.Type = LightType.Point;
            d3dLight.Phi = 0;
            d3dLight.Theta = 0;
            light.AnimatedProperties.Add(LightPropertyIndex.Type);
        }
    }

    private static PropertySet<ReverbPropertyIndex> ReadReverbProperties(ThnValue table, ref ThornReverbProperties properties)
    {
        PropertySet<ReverbPropertyIndex> given = default;
        if (GetValue(ref properties.Environment, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Environment]))
        {
            given.Add(ReverbPropertyIndex.Environment);
        }
        if (GetValue(ref properties.Volume, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Volume]))
        {
            given.Add(ReverbPropertyIndex.Volume);
        }
        if (GetValue(ref properties.Decay, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Decay]))
        {
            given.Add(ReverbPropertyIndex.Decay);
        }
        if (GetValue(ref properties.Damping, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Damping]))
        {
            given.Add(ReverbPropertyIndex.Damping);
        }
        return given;
    }

    private static PropertySet<AudioPropertyIndex> ReadAudioProperties(ThnValue table, ref ThornAudioProperties properties)
    {
        PropertySet<AudioPropertyIndex> given = default;
        if (GetValue(ref properties.Attenuation, table, "attenuation"))
        {
            given.Add(AudioPropertyIndex.Attenuation);
        }
        if (GetValue(ref properties.Pan, table, "pan"))
        {
            given.Add(AudioPropertyIndex.Pan);
        }
        if (GetValue(ref properties.MinimumDistance, table, "dmin"))
        {
            given.Add(AudioPropertyIndex.MinimumDistance);
        }
        if (GetValue(ref properties.MaximumDistance, table, "dmax"))
        {
            given.Add(AudioPropertyIndex.MaximumDistance);
        }
        if (GetValue(ref properties.InsideConeAngle, table, "ain"))
        {
            given.Add(AudioPropertyIndex.InsideConeAngle);
        }
        if (GetValue(ref properties.OutsideConeAngle, table, "aout"))
        {
            given.Add(AudioPropertyIndex.OutsideConeAngle);
        }
        if (GetValue(ref properties.OutsideConeAttenuation, table, "atout"))
        {
            given.Add(AudioPropertyIndex.OutsideConeAttenuation);
        }
        if (GetValue(ref properties.ReverbMix, table, "rmix"))
        {
            given.Add(AudioPropertyIndex.ReverbMix);
        }
        return given;
    }

    private static void ReadParameterCurve(ThornEvent scriptEvent, ThnValue table)
    {
        ThnValue clsid = ValueOf(table, "CLSID");
        ThnValue points = ValueOf(table, "points");
        if (clsid.IsNil || points.IsNil)
        {
            return;
        }

        string? name = ToText(clsid);
        if (name == null)
        {
            return;
        }

        ParameterCurve? curve = ThornCurveTypes.Create(name);
        if (curve == null)
        {
            Log.Warning($"THORN: Unable to create param curve {name}.");
            return;
        }

        scriptEvent.ParameterCurve = curve;
        uint pointIndex = 1;
        ThnValue point = ValueOf(points, pointIndex);
        while (!point.IsNil)
        {
            ThnValue time = ValueOf(point, 1);
            ThnValue value = ValueOf(point, 2);
            float inTangent = (float)ValueOf(point, 3).Number;
            float outTangent = (float)ValueOf(point, 4).Number;
            if (!time.IsNil)
            {
                curve.AddKey((float)time.Number, (float)value.Number, inTangent, outTangent);
            }
            pointIndex++;
            point = ValueOf(points, pointIndex);
        }
    }

    private static void ReadIKProperties(ThornIKEvent ikEvent, ThnValue table)
    {
        ThnValue value = ValueOf(table, "end_effector");
        if (!value.IsNil)
        {
            ikEvent.EndEffector = ToText(value);
        }
        value = ValueOf(table, "target_part");
        if (!value.IsNil)
        {
            ikEvent.TargetPart = ToText(value);
        }
        GetValue(ref ikEvent.TargetType, table, "target_type");
        GetValue(ref ikEvent.IKId, table, "ik_id");
        GetValue(ref ikEvent.CountToRoot, table, "count_to_root");
        GetValue(ref ikEvent.DampingFactor, table, "damping");
        ikEvent.UpAxis = GetAxis(table, "up", ikEvent.UpAxis);
        ikEvent.FrontAxis = GetAxis(table, "front", ikEvent.FrontAxis);
        GetValue(ref ikEvent.PointAt, table, "point_at");
        GetValue(ref ikEvent.MoveTo, table, "move_to");
        GetValue(ref ikEvent.TransitionDuration, table, "transition_duration");
    }

    private static int FindNamedEntity(ThnValue entities, uint index, out bool named)
    {
        ThnValue name = ValueOf(entities, index);
        named = !name.IsNil;
        if (named && ToText(name) is string text && s_entityIndex.TryGetValue(text, out int id))
        {
            return id;
        }
        return ThornEntity.InvalidIndex;
    }

    private static string EventTypeName(uint type) => type < s_eventTypeNames.Length ? s_eventTypeNames[type] : "<out of range>";

    private sealed class Parser(ThornPlayer player)
    {
        private int _currentEntity = ThornEntity.InvalidIndex;

        public void ReadEntity(ThnValue key, ThnValue table)
        {
            ThnValue value = ValueOf(table, "type");
            if (!IsTable(table) || value.IsNil)
            {
                return;
            }

            uint flags = ToUInt32(ValueOf(table, "flags").Number);
            ThornEntity common = new()
            {
                Orientation = Matrix3.Identity,
                EntityType = (ThornEntityType)ToInt32(value.Number),
                IsReference = (flags & ReferenceEntityFlag) != 0,
                LitAmbient = (flags & LitAmbientEntityFlag) != 0,
                LitDynamic = (flags & LitDynamicEntityFlag) != 0,
                Is3DSound = (flags & SpatialSoundEntityFlag) != 0,
            };

            value = ValueOf(table, "entity_name");
            common.Label = ToText(IsString(value) ? value : key);

            value = ValueOf(table, "template_name");
            if (ToText(value) is string name)
            {
                common.TemplateName = name == "NULL" ? "" : name;
            }

            GetValue(ref common.LightGroup, table, "lt_grp");
            GetValue(ref common.SortGroup, table, "srt_grp");
            byte userFlags = 0;
            GetValue(ref userFlags, table, "usr_flg");
            common.IsStarSphere = (userFlags & 1) != 0;
            common.IsBackdrop = (userFlags & 2) != 0;

            switch (common.EntityType)
            {
                case ThornEntityType.ParticleSystem:
                {
                    common.TemplateName ??= common.Label;
                    ThornParticleSystemEntity particleSystem = new();
                    GetValue(ref particleSystem.Parameter, ValueOf(table, "psysprops"), "sparam");
                    AddEntity(particleSystem, common, table);
                    break;
                }
                case ThornEntityType.Compound:
                case ThornEntityType.Deformable:
                {
                    common.TemplateName ??= common.Label;
                    ThornCompoundEntity compound = new();
                    GetValue(ref compound.FloorHeight, ValueOf(table, "compoundprops"), "floor_height");
                    AddEntity(compound, common, table);
                    break;
                }
                case ThornEntityType.Marker:
                case ThornEntityType.Hardpoint:
                    AddEntity(new ThornEntity(), common, table);
                    break;
                case ThornEntityType.Sound:
                {
                    value = ValueOf(table, "audioprops");
                    if (common.TemplateName == null && IsTable(value))
                    {
                        common.TemplateName = GetString(value, "archetype");
                    }
                    ThornSoundEntity sound = new();
                    sound.Properties.MinimumDistance = 1.0f;
                    sound.Properties.MaximumDistance = 1.0e9f;
                    sound.Properties.InsideConeAngle = 360;
                    sound.Properties.OutsideConeAngle = 360;
                    ReadAudioProperties(value, ref sound.Properties);
                    AddEntity(sound, common, table);
                    break;
                }
                case ThornEntityType.Camera:
                case ThornEntityType.Monitor:
                {
                    ThornCameraEntity camera = new();
                    camera.Properties.HorizontalFov = 60;
                    camera.Properties.NearPlane = 0.1f;
                    camera.Properties.FarPlane = 100000;
                    camera.Properties.AspectRatio = 4.0f / 3.0f;

                    value = ValueOf(table, "cameraprops");
                    GetValue(ref camera.Properties.HorizontalFov, value, "fovh");
                    GetValue(ref camera.Properties.AspectRatio, value, "hvaspect");
                    GetValue(ref camera.Properties.NearPlane, value, "nearplane");
                    GetValue(ref camera.Properties.FarPlane, value, "farplane");
                    AddEntity(camera, common, table);
                    break;
                }
                case ThornEntityType.Light:
                {
                    ThornLightEntity light = new();
                    ThornUtilities.InitializeLight(ref light.Properties);

                    value = ValueOf(table, "lightprops");
                    if (IsTable(value))
                    {
                        PropertySet<LightPropertyIndex> given = ReadLightProperties(value, ref light.Properties);
                        if (!given.Contains(LightPropertyIndex.Type))
                        {
                            ThornUtilities.ComputeD3DLight(light.Properties, ref light.Properties.D3DLight);
                        }
                    }
                    AddEntity(light, common, table);
                    break;
                }
                case ThornEntityType.Scene:
                case ThornEntityType.SubScene:
                {
                    ThornSceneEntity scene = new();
                    value = ValueOf(table, "ambient");
                    if (!value.IsNil)
                    {
                        scene.Properties.Ambient = GetColor(value);
                    }

                    scene.Properties.UpAxis = GetAxis(table, "up", Axis.Undefined);
                    scene.Properties.FrontAxis = GetAxis(table, "front", Axis.Undefined);

                    ReadFogProperties(table, ref scene.Properties.Fog);
                    AddEntity(scene, common, table);
                    break;
                }
                case ThornEntityType.MotionPath:
                {
                    ThornMotionPathEntity motionPath = new();
                    value = ValueOf(table, "pathprops");
                    if (IsTable(value))
                    {
                        ReadPathProperties(value, ref motionPath.Properties);
                    }
                    AddEntity(motionPath, common, table);
                    break;
                }
            }
        }

        public void ReadEvent(ThnValue key, ThnValue table)
        {
            if (!IsTable(table))
            {
                return;
            }

            ThornEventType type = (ThornEventType)ToUInt32(ValueOf(table, 2).Number);
            ThornEvent scriptEvent = new() { EventTime = ToUInt32(ValueOf(table, 1).Number * 1000.0) };

            ThnValue entities = ValueOf(table, 3);
            if (type == ThornEventType.Undefined || !IsTable(entities))
            {
                return;
            }

            ThornEntity? entity = null;
            ThornEntity? targetEntity = null;

            scriptEvent.EntityIndex = FindNamedEntity(entities, 1, out _);
            if (scriptEvent.EntityIndex != ThornEntity.InvalidIndex)
            {
                entity = player.GetEntityData(scriptEvent.EntityIndex);
            }

            scriptEvent.TargetEntityIndex = FindNamedEntity(entities, 2, out bool named);
            if (scriptEvent.TargetEntityIndex != ThornEntity.InvalidIndex)
            {
                targetEntity = player.GetEntityData(scriptEvent.TargetEntityIndex);
            }
            else if (named)
            {
                Log.Warning($"THORN: Failed to create event of type {(uint)type}({EventTypeName((uint)type)}).  Secondary entity not found.");
            }

            uint flags = 0;
            ThnValue properties = ValueOf(table, 4);
            if (IsTable(properties))
            {
                ThnValue value = ValueOf(properties, "duration");
                if (value.IsNil)
                {
                    flags = UseScriptDurationFlag;
                }
                else
                {
                    scriptEvent.Duration = ToInt32(value.Number * 1000.0);
                }

                GetValue(ref flags, properties, "flags");
                scriptEvent.UseScriptDuration = (flags & UseScriptDurationFlag) != 0;
                GetValue(ref scriptEvent.EventFlags, properties, "event_flags");

                value = ValueOf(properties, "param_curve");
                if (IsTable(value))
                {
                    ReadParameterCurve(scriptEvent, value);
                }

                GetValue(ref scriptEvent.ParameterCurvePeriod, properties, "pcurve_period");
            }

            if (type == ThornEventType.StartPathAnimation)
            {
                bool targetIsSceneObject = targetEntity != null && targetEntity.EntityType is > ThornEntityType.Invalid and <= ThornEntityType.Hardpoint;
                if (targetIsSceneObject)
                {
                    type = ThornEventType.AttachEntity;
                }
            }
            else
            {
                if (type == OldEventStart)
                {
                    type = entity != null && entity.EntityType == ThornEntityType.Sound ? ThornEventType.StartSound :
                        ThornEventType.StartMotion;
                }

                if (type == ThornEventType.StartSound)
                {
                    if ((flags & SpatialSoundFlag) != 0 && entity != null)
                    {
                        ThornSoundEntity sound = new();
                        sound.CopyFrom(entity);
                        if (entity.EntityType == ThornEntityType.Sound && entity is ThornSoundEntity soundEntity)
                        {
                            sound.Properties = soundEntity.Properties;
                        }
                        sound.Is3DSound = true;
                        sound.LitAmbient = true;
                        player.SetEntityData(scriptEvent.EntityIndex, sound);
                    }
                }
            }

            if (type == ThornEventType.StartIK && scriptEvent.EventTime == 0)
            {
                scriptEvent.EventTime = 1;
            }

            if (ScriptEvent.Create(type, scriptEvent) is ScriptEvent created &&
                ReadEventProperties(type, created.Data, properties, entity, flags))
            {
                player.AddEvent(created.Data);
            }
        }

        private void ReadUserProperty(ThnValue name, ThnValue value)
        {
            if (_currentEntity != ThornEntity.InvalidIndex && !value.IsNil && !name.IsNil && IsString(value))
            {
                player.SetEntityUserString(_currentEntity, ToText(name), ToText(value));
            }
        }

        private void AddEntity(ThornEntity entity, ThornEntity common, ThnValue table)
        {
            entity.CopyFrom(common);

            ThnValue value = ValueOf(table, "spatialprops");
            if (!value.IsNil)
            {
                ThnValue position = ValueOf(value, "pos");
                if (!position.IsNil)
                {
                    entity.Position = GetVector(position);
                }
                ThnValue orientation = ValueOf(value, "orient");
                if (!orientation.IsNil)
                {
                    GetOrientation(ref entity.Orientation, orientation);
                }
            }

            player.AddEntity(entity, out _currentEntity);

            if (entity.Label != null)
            {
                s_entityIndex[entity.Label] = _currentEntity;
            }

            value = ValueOf(table, "userprops");
            ForEach(value, ReadUserProperty);

            _currentEntity = ThornEntity.InvalidIndex;
        }

        private static void ReadPathProperties(ThnValue properties, ref MotionPathProperties pathProperties)
        {
            ThnValue type = ValueOf(properties, "path_type");
            if (!type.IsNil)
            {
                pathProperties.PathType = ToText(type);
                SplinePath? path = ThornPathTypes.Create(pathProperties.PathType);
                pathProperties.Path = path;
                if (path != null && GetString(properties, "path_data") is string pathData)
                {
                    path.FromString(pathData);
                }
            }
            else
            {
                pathProperties.PathType = ThornPathTypes.SplinePathName;
                SplinePath? path = ThornPathTypes.Create(ThornPathTypes.SplinePathName);
                if (path != null)
                {
                    pathProperties.Path = path;
                    ThnValue points = ValueOf(properties, "control_pts");
                    if (!points.IsNil)
                    {
                        List<Vector> controlPoints = [];
                        for (uint pointIndex = 1; !ValueOf(points, pointIndex).IsNil; pointIndex++)
                        {
                            controlPoints.Add(GetVector(ValueOf(points, pointIndex)));
                        }
                        path.SetControlPoints(controlPoints);
                    }
                }
            }
        }

        private bool ReadEventProperties(ThornEventType type, ThornEvent eventData, ThnValue properties, ThornEntity? entity, uint flags)
        {
            bool hasProperties = IsTable(properties);
            switch (type)
            {
                case ThornEventType.StartIK:
                    if (hasProperties)
                    {
                        ReadIKProperties((ThornIKEvent)eventData, properties);
                    }
                    break;

                case ThornEventType.StartMotion:
                    if (hasProperties)
                    {
                        ThornMotionEvent motion = (ThornMotionEvent)eventData;

                        ThnValue value = ValueOf(properties, "animation");
                        motion.ScriptName = IsString(value) ? ToText(value) : null;

                        value = ValueOf(properties, "locked_bone");
                        motion.LockedBone = IsString(value) ? ToText(value) : null;

                        GetValue(ref motion.StartTime, properties, "start_time");
                        GetValue(ref motion.TransitionDuration, properties, "trans_time");
                        GetValue(ref motion.TimeScale, properties, "time_scale");
                        GetValue(ref motion.Weight, properties, "weight");

                        value = ValueOf(properties, "loop");
                        motion.Loop = (flags & LoopMotionFlag) != 0 || (!value.IsNil && value.Number > 0);

                        if (entity != null && entity.EntityType == ThornEntityType.Compound)
                        {
                            GetValue(ref motion.TranslationScale, properties, "trans_scale");
                        }
                        else
                        {
                            GetValue(ref motion.Heading, properties, "heading");
                        }
                    }
                    break;

                case ThornEventType.StartSound:
                {
                    ThornSoundEvent sound = (ThornSoundEvent)eventData;
                    sound.Loop = (flags & LoopSoundFlag) != 0;
                    sound.StartTime = 0;
                    GetValue(ref sound.StartTime, properties, "start_time");
                    break;
                }

                case ThornEventType.StartPathAnimation:
                    if (hasProperties)
                    {
                        ThornPathAnimationEvent path = (ThornPathAnimationEvent)eventData;
                        path.UpdatePosition = (flags & UpdatePositionFlag) != 0;
                        path.UpdateOrientation = (flags & UpdateOrientationFlag) != 0;
                        path.LookAtEntity = (flags & LookAtEntityFlag) != 0;
                        GetValue(ref path.StartPercent, properties, "start_percent");
                        GetValue(ref path.StartPercent, properties, "percent1");
                        GetValue(ref path.StopPercent, properties, "stop_percent");
                        GetValue(ref path.StopPercent, properties, "percent2");
                        path.UpAxis = GetAxis(properties, "up", path.UpAxis);
                        path.FrontAxis = GetAxis(properties, "front", path.FrontAxis);

                        ThnValue value = ValueOf(properties, "offset");
                        if (!value.IsNil)
                        {
                            path.Offset = GetVector(value);
                        }
                    }
                    break;

                case ThornEventType.AttachEntity:
                    if (hasProperties)
                    {
                        ThornAttachEntityEvent attach = (ThornAttachEntityEvent)eventData;
                        attach.UpdatePosition = (flags & UpdatePositionFlag) != 0;
                        attach.UpdateOrientation = (flags & UpdateOrientationFlag) != 0;
                        attach.LookAtEntity = (flags & LookAtEntityFlag) != 0;
                        attach.EntityRelative = (flags & EntityRelativeFlag) != 0;
                        attach.ParentChild = (flags & ParentChildFlag) != 0;
                        attach.OrientationRelative = (flags & OrientationRelativeFlag) != 0;

                        ThnValue value = ValueOf(properties, "offset");
                        if (!value.IsNil)
                        {
                            attach.Offset = GetVector(value);
                        }
                        value = ValueOf(properties, "target_part");
                        if (!value.IsNil)
                        {
                            attach.TargetPart = ToText(value);
                        }
                        GetValue(ref attach.TargetType, properties, "target_type");
                        attach.UpAxis = GetAxis(properties, "up", attach.UpAxis);
                        attach.FrontAxis = GetAxis(properties, "front", attach.FrontAxis);
                    }
                    break;

                case ThornEventType.ConnectHardpoints:
                    if (hasProperties)
                    {
                        ThornConnectHardpointsEvent connect = (ThornConnectHardpointsEvent)eventData;

                        ThnValue value = ValueOf(properties, "hardpoint");
                        if (!value.IsNil)
                        {
                            connect.Hardpoint = ToText(value);
                        }
                        value = ValueOf(properties, "parent_hardpoint");
                        if (!value.IsNil)
                        {
                            connect.ParentHardpoint = ToText(value);
                        }
                    }
                    break;

                case ThornEventType.StartLightPropertyAnimation:
                {
                    ThornLightPropertyAnimationEvent light = (ThornLightPropertyAnimationEvent)eventData;
                    ThnValue value = ValueOf(properties, "lightprops");
                    if (IsTable(value))
                    {
                        light.AnimatedProperties = ReadLightProperties(value, ref light.TargetProperties);
                        ConvertLightProperties(light);
                    }
                    break;
                }

                case ThornEventType.StartCameraPropertyAnimation:
                {
                    ThornCameraPropertyAnimationEvent camera = (ThornCameraPropertyAnimationEvent)eventData;
                    ThnValue cameraProperties = ValueOf(properties, "cameraprops");
                    if (IsTable(cameraProperties))
                    {
                        if (GetValue(ref camera.TargetProperties.HorizontalFov, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.HorizontalFov]))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.HorizontalFov);
                        }
                        if (GetValue(ref camera.TargetProperties.NearPlane, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.Near]))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.Near);
                        }
                        if (GetValue(ref camera.TargetProperties.FarPlane, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.Far]))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.Far);
                        }
                        if (GetValue(ref camera.TargetProperties.AspectRatio, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.Aspect]))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.Aspect);
                        }
                    }
                    break;
                }

                case ThornEventType.StartSpatialPropertyAnimation:
                {
                    ThornSpatialPropertyAnimationEvent spatial = (ThornSpatialPropertyAnimationEvent)eventData;
                    spatial.QuaternionOrientation = (flags & QuaternionOrientationFlag) != 0;
                    ThnValue spatialProperties = ValueOf(properties, "spatialprops");
                    if (!spatialProperties.IsNil)
                    {
                        ThnValue value = ValueOf(spatialProperties, "axisrot");
                        if (IsTable(value))
                        {
                            spatial.AnimatedProperties.Add(SpatialPropertyIndex.AxisRotation);
                            spatial.AxisRotationAngle = (float)ValueOf(value, 1).Number;
                            spatial.AxisRotationAxis = (Axis)ToInt32(ValueOf(value, 2).Number);
                        }

                        value = ValueOf(spatialProperties, "pos");
                        if (!value.IsNil)
                        {
                            spatial.AnimatedProperties.Add(SpatialPropertyIndex.Position);
                            spatial.TargetProperties.Transform.Translation = GetVector(value);
                        }

                        value = ValueOf(spatialProperties, "q_orient");
                        if (!value.IsNil)
                        {
                            spatial.AnimatedProperties.Add(SpatialPropertyIndex.Orientation);
                            spatial.TargetProperties.Orientation = GetQuaternion(value);
                            spatial.QuaternionOrientation = true;
                        }
                        else
                        {
                            value = ValueOf(spatialProperties, "orient");
                            if (!value.IsNil)
                            {
                                spatial.AnimatedProperties.Add(SpatialPropertyIndex.Orientation);
                                GetOrientation(ref spatial.TargetProperties.Transform.Orientation, value);
                            }
                        }
                    }

                    if (GetString(properties, "target_part") is string targetPart)
                    {
                        spatial.TargetPart = targetPart;
                    }
                    GetValue(ref spatial.TargetType, properties, "target_type");
                    break;
                }

                case ThornEventType.StartSubScene:
                {
                    ThornSubSceneEvent subScene = (ThornSubSceneEvent)eventData;
                    subScene.StartTime = 0;
                    GetValue(ref subScene.StartTime, properties, "start_time");
                    break;
                }

                case ThornEventType.StartParticleSystemPropertyAnimation:
                {
                    ThornParticleSystemPropertyAnimationEvent particleSystem = (ThornParticleSystemPropertyAnimationEvent)eventData;
                    if (GetValue(ref particleSystem.TargetParameter, ValueOf(properties, "psysprops"), "sparam"))
                    {
                        particleSystem.AnimatesParameter = true;
                    }
                    break;
                }

                case ThornEventType.StartAudioPropertyAnimation:
                {
                    ThornAudioPropertyAnimationEvent audio = (ThornAudioPropertyAnimationEvent)eventData;
                    audio.AnimatedProperties = ReadAudioProperties(ValueOf(properties, "audioprops"), ref audio.TargetProperties);
                    break;
                }

                case ThornEventType.StartFogPropertyAnimation:
                {
                    ThornFogPropertyAnimationEvent fog = (ThornFogPropertyAnimationEvent)eventData;
                    ThnValue value = ValueOf(properties, "fogprops");
                    if (IsTable(value))
                    {
                        fog.AnimatedProperties = ReadFogProperties(value, ref fog.TargetProperties);
                    }
                    break;
                }

                case ThornEventType.StartReverbPropertyAnimation:
                {
                    ThornReverbPropertyAnimationEvent reverb = (ThornReverbPropertyAnimationEvent)eventData;
                    ThnValue value = ValueOf(properties, "reverbprops");
                    if (IsTable(value))
                    {
                        reverb.AnimatedProperties = ReadReverbProperties(value, ref reverb.TargetProperties);
                    }
                    break;
                }

                case ThornEventType.StartFloorHeightAnimation:
                {
                    ThornFloorHeightAnimationEvent floorHeight = (ThornFloorHeightAnimationEvent)eventData;
                    GetValue(ref floorHeight.FloorHeight, properties, "floor_height");
                    if (GetString(properties, "target_part") is string targetPart)
                    {
                        floorHeight.TargetPart = targetPart;
                    }
                    GetValue(ref floorHeight.TargetType, properties, "target_type");
                    break;
                }
            }
            return true;
        }
    }
}
