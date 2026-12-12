using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public static class ThornReader
{
    private const uint OldEventStart = 23;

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

    private static bool GetValue(ref D3DLightType value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? (D3DLightType)ToInt32(number) : value;
        return found;
    }

    private static Axis GetAxis(ThnValue table, string name, uint defaultValue)
    {
        GetValue(ref defaultValue, table, name);
        return (Axis)defaultValue;
    }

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

    private static uint Bit<T>(T index) where T : Enum => 1u << Convert.ToInt32(index);

    private static uint ReadFogProperties(ThnValue table, ref ThornFogProperties properties)
    {
        uint given = 0;
        if (GetValue(ref properties.FogOn, table, s_fogPropertyNames[(int)FogPropertyIndex.IsOn]))
        {
            given |= Bit(FogPropertyIndex.IsOn);
        }
        if (GetValue(ref properties.FogTable, table, s_fogPropertyNames[(int)FogPropertyIndex.Table]))
        {
            given |= Bit(FogPropertyIndex.Table);
        }
        ThnValue value = ValueOf(table, s_fogPropertyNames[(int)FogPropertyIndex.Color]);
        if (!value.IsNil)
        {
            properties.FogColor = GetColor(value);
            given |= Bit(FogPropertyIndex.Color);
        }
        if (GetValue(ref properties.FogMode, table, s_fogPropertyNames[(int)FogPropertyIndex.Mode]))
        {
            given |= Bit(FogPropertyIndex.Mode);
        }
        if (GetValue(ref properties.FogStart, table, s_fogPropertyNames[(int)FogPropertyIndex.Start]))
        {
            given |= Bit(FogPropertyIndex.Start);
        }
        if (GetValue(ref properties.FogEnd, table, s_fogPropertyNames[(int)FogPropertyIndex.End]))
        {
            given |= Bit(FogPropertyIndex.End);
        }
        if (GetValue(ref properties.FogDensity, table, s_fogPropertyNames[(int)FogPropertyIndex.Density]))
        {
            given |= Bit(FogPropertyIndex.Density);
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

    private static uint ReadLightProperties(ThnValue table, ref ThornLightProperties properties)
    {
        ref D3DLight light = ref properties.D3DLight;
        uint given = 0;

        if (GetValue(ref properties.IsOn, table, s_lightPropertyNames[(int)LightPropertyIndex.IsOn]))
        {
            given |= Bit(LightPropertyIndex.IsOn);
        }
        if (GetValue(ref properties.Infinite, table, s_lightPropertyNames[(int)LightPropertyIndex.Infinite]))
        {
            given |= Bit(LightPropertyIndex.Infinite);
        }

        ThnValue value = ValueOf(table, s_lightPropertyNames[(int)LightPropertyIndex.Color]);
        if (!value.IsNil)
        {
            properties.Color = GetColor(value);
            given |= Bit(LightPropertyIndex.Color);
        }

        if (ReadLightColor(table, LightPropertyIndex.Diffuse, ref light.Diffuse))
        {
            given |= Bit(LightPropertyIndex.Diffuse);
        }
        if (ReadLightColor(table, LightPropertyIndex.Specular, ref light.Specular))
        {
            given |= Bit(LightPropertyIndex.Specular);
        }
        if (ReadLightColor(table, LightPropertyIndex.Ambient, ref light.Ambient))
        {
            given |= Bit(LightPropertyIndex.Ambient);
        }

        value = ValueOf(table, s_lightPropertyNames[(int)LightPropertyIndex.Direction]);
        if (!value.IsNil)
        {
            properties.Direction = GetVector(value);
            given |= Bit(LightPropertyIndex.Direction);
        }

        value = ValueOf(table, s_lightPropertyNames[(int)LightPropertyIndex.Attenuation]);
        if (!value.IsNil)
        {
            Vector attenuation = GetVector(value);
            light.ConstantAttenuation = attenuation.X;
            light.LinearAttenuation = attenuation.Y;
            light.QuadraticAttenuation = attenuation.Z;
            given |= Bit(LightPropertyIndex.Attenuation);
        }

        if (GetValue(ref light.Type, table, s_lightPropertyNames[(int)LightPropertyIndex.Type]))
        {
            given |= Bit(LightPropertyIndex.Type);
        }
        if (GetValue(ref properties.Range, table, s_lightPropertyNames[(int)LightPropertyIndex.Range]))
        {
            light.Range = properties.Range;
            given |= Bit(LightPropertyIndex.Range);
        }
        if (GetValue(ref properties.Cutoff, table, s_lightPropertyNames[(int)LightPropertyIndex.Cutoff]))
        {
            light.Phi = properties.Cutoff * MathConstants.DegreesToRadians;
            given |= Bit(LightPropertyIndex.Cutoff);
        }
        if (GetValue(ref light.Theta, table, s_lightPropertyNames[(int)LightPropertyIndex.Theta]))
        {
            light.Theta *= MathConstants.DegreesToRadians;
            given |= Bit(LightPropertyIndex.Theta);
        }
        return given;
    }

    private static void ConvertLightProperties(ThornLightPropertyAnimationEvent light)
    {
        ref D3DLight d3dLight = ref light.TargetProperties.D3DLight;

        if ((light.PropertyMask & Bit(LightPropertyIndex.Color)) != 0)
        {
            d3dLight.Diffuse.R = light.TargetProperties.Color.R * (1.0f / 255.0f);
            d3dLight.Diffuse.G = light.TargetProperties.Color.G * (1.0f / 255.0f);
            d3dLight.Diffuse.B = light.TargetProperties.Color.B * (1.0f / 255.0f);
            d3dLight.Diffuse.A = 1.0f;
            light.PropertyMask |= Bit(LightPropertyIndex.Diffuse);
        }

        if ((light.PropertyMask & Bit(LightPropertyIndex.Infinite)) != 0)
        {
            d3dLight.Type = light.TargetProperties.Infinite ? D3DLightType.Directional : D3DLightType.Spot;
            light.PropertyMask &= ~Bit(LightPropertyIndex.Infinite);
            light.PropertyMask |= Bit(LightPropertyIndex.Type);
        }

        if ((light.PropertyMask & Bit(LightPropertyIndex.Cutoff)) != 0 && d3dLight.Phi < 0)
        {
            d3dLight.Type = D3DLightType.Point;
            d3dLight.Phi = 0;
            d3dLight.Theta = 0;
            light.PropertyMask |= Bit(LightPropertyIndex.Type);
        }
    }

    private static uint ReadReverbProperties(ThnValue table, ref ThornReverbProperties properties)
    {
        uint given = 0;
        if (GetValue(ref properties.Environment, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Environment]))
        {
            given |= Bit(ReverbPropertyIndex.Environment);
        }
        if (GetValue(ref properties.Volume, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Volume]))
        {
            given |= Bit(ReverbPropertyIndex.Volume);
        }
        if (GetValue(ref properties.Decay, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Decay]))
        {
            given |= Bit(ReverbPropertyIndex.Decay);
        }
        if (GetValue(ref properties.Damping, table, s_reverbPropertyNames[(int)ReverbPropertyIndex.Damping]))
        {
            given |= Bit(ReverbPropertyIndex.Damping);
        }
        return given;
    }

    private static AudioProperties ReadAudioProperties(ThnValue table, ref ThornAudioProperties properties)
    {
        AudioProperties given = AudioProperties.None;
        if (GetValue(ref properties.Attenuation, table, "attenuation"))
        {
            given |= AudioProperties.Attenuation;
        }
        if (GetValue(ref properties.Pan, table, "pan"))
        {
            given |= AudioProperties.Pan;
        }
        if (GetValue(ref properties.MinimumDistance, table, "dmin"))
        {
            given |= AudioProperties.MinimumDistance;
        }
        if (GetValue(ref properties.MaximumDistance, table, "dmax"))
        {
            given |= AudioProperties.MaximumDistance;
        }
        if (GetValue(ref properties.InsideConeAngle, table, "ain"))
        {
            given |= AudioProperties.InsideConeAngle;
        }
        if (GetValue(ref properties.OutsideConeAngle, table, "aout"))
        {
            given |= AudioProperties.OutsideConeAngle;
        }
        if (GetValue(ref properties.OutsideConeAttenuation, table, "atout"))
        {
            given |= AudioProperties.OutsideConeAttenuation;
        }
        if (GetValue(ref properties.ReverbMix, table, "rmix"))
        {
            given |= AudioProperties.ReverbMix;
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
        ikEvent.UpAxis = GetAxis(table, "up", (uint)ikEvent.UpAxis);
        ikEvent.FrontAxis = GetAxis(table, "front", (uint)ikEvent.FrontAxis);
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

            ThornEntity common = new()
            {
                Orientation = Matrix3.Identity,
                EntityType = (ThornEntityType)ToInt32(value.Number),
                Flags = (ThornEntityFlags)ToUInt32(ValueOf(table, "flags").Number),
            };

            value = ValueOf(table, "entity_name");
            common.Label = ToText(IsString(value) ? value : key);

            value = ValueOf(table, "template_name");
            if (IsString(value))
            {
                string name = ToText(value)!;
                common.TemplateName = name == "NULL" ? "" : name;
            }

            GetValue(ref common.LightGroup, table, "lt_grp");
            GetValue(ref common.SortGroup, table, "srt_grp");
            GetValue(ref common.UserFlag, table, "usr_flg");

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
                        uint given = ReadLightProperties(value, ref light.Properties);
                        bool typeGiven = (given & Bit(LightPropertyIndex.Type)) != 0;
                        if (!typeGiven)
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

                    scene.Properties.UpAxis = GetAxis(table, "up", (uint)Axis.Undefined);
                    scene.Properties.FrontAxis = GetAxis(table, "front", (uint)Axis.Undefined);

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

            uint type = ToUInt32(ValueOf(table, 2).Number);
            ThornEvent scriptEvent = new() { EventTime = ToUInt32(ValueOf(table, 1).Number * 1000.0) };

            ThnValue entities = ValueOf(table, 3);
            if (type == (uint)ThornEventType.Undefined || !IsTable(entities))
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
                Log.Warning($"THORN: Failed to create event of type {type}({EventTypeName(type)}).  Secondary entity not found.");
            }

            ThnValue properties = ValueOf(table, 4);
            if (IsTable(properties))
            {
                ThnValue value = ValueOf(properties, "duration");
                if (value.IsNil)
                {
                    scriptEvent.Flags |= ThornEventFlags.UseScriptDuration;
                }
                else
                {
                    scriptEvent.Duration = ToInt32(value.Number * 1000.0);
                }

                uint flags = (uint)scriptEvent.Flags;
                GetValue(ref flags, properties, "flags");
                scriptEvent.Flags = (ThornEventFlags)flags;
                GetValue(ref scriptEvent.EventFlags, properties, "event_flags");

                value = ValueOf(properties, "param_curve");
                if (IsTable(value))
                {
                    ReadParameterCurve(scriptEvent, value);
                }

                GetValue(ref scriptEvent.ParameterCurvePeriod, properties, "pcurve_period");
            }

            if (type == (uint)ThornEventType.StartPathAnimation)
            {
                bool targetIsSceneObject = targetEntity != null && targetEntity.EntityType is > ThornEntityType.Invalid and <= ThornEntityType.Hardpoint;
                if (targetIsSceneObject)
                {
                    type = (uint)ThornEventType.AttachEntity;
                }
            }
            else
            {
                if (type == OldEventStart)
                {
                    type = (uint)(entity != null && entity.EntityType == ThornEntityType.Sound ? ThornEventType.StartSound :
                        ThornEventType.StartMotion);
                }

                if (type == (uint)ThornEventType.StartSound)
                {
                    if ((scriptEvent.Flags & ThornEventFlags.Sound3D) != 0 && entity != null)
                    {
                        ThornSoundEntity sound = new();
                        sound.CopyFrom(entity);
                        if (entity.EntityType == ThornEntityType.Sound && entity is ThornSoundEntity soundEntity)
                        {
                            sound.Properties = soundEntity.Properties;
                        }
                        sound.Flags |= ThornEntityFlags.Sound3D;
                        player.SetEntityData(scriptEvent.EntityIndex, sound);
                    }
                    scriptEvent.Flags &= ~(ThornEventFlags.Sound3D | ThornEventFlags.StreamSound);
                }
            }

            if (type == (uint)ThornEventType.StartIK && scriptEvent.EventTime == 0)
            {
                scriptEvent.EventTime = 1;
            }

            if (ScriptEvent.Create((ThornEventType)type, scriptEvent) is ScriptEvent created &&
                ReadEventProperties((ThornEventType)type, created.Data, properties, entity))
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

        private bool ReadEventProperties(ThornEventType type, ThornEvent eventData, ThnValue properties, ThornEntity? entity)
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
                        if (!value.IsNil && value.Number > 0)
                        {
                            motion.Flags |= ThornEventFlags.LoopMotion;
                        }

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
                    sound.StartTime = 0;
                    GetValue(ref sound.StartTime, properties, "start_time");
                    break;
                }

                case ThornEventType.StartPathAnimation:
                    if (hasProperties)
                    {
                        ThornPathAnimationEvent path = (ThornPathAnimationEvent)eventData;
                        GetValue(ref path.StartPercent, properties, "start_percent");
                        GetValue(ref path.StartPercent, properties, "percent1");
                        GetValue(ref path.StopPercent, properties, "stop_percent");
                        GetValue(ref path.StopPercent, properties, "percent2");
                        path.UpAxis = GetAxis(properties, "up", (uint)path.UpAxis);
                        path.FrontAxis = GetAxis(properties, "front", (uint)path.FrontAxis);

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
                        attach.UpAxis = GetAxis(properties, "up", (uint)attach.UpAxis);
                        attach.FrontAxis = GetAxis(properties, "front", (uint)attach.FrontAxis);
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
                        light.PropertyMask = ReadLightProperties(value, ref light.TargetProperties);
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
                            camera.PropertyMask |= Bit(CameraPropertyIndex.HorizontalFov);
                        }
                        if (GetValue(ref camera.TargetProperties.NearPlane, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.Near]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.Near);
                        }
                        if (GetValue(ref camera.TargetProperties.FarPlane, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.Far]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.Far);
                        }
                        if (GetValue(ref camera.TargetProperties.AspectRatio, cameraProperties, s_cameraPropertyNames[(int)CameraPropertyIndex.Aspect]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.Aspect);
                        }
                    }
                    break;
                }

                case ThornEventType.StartSpatialPropertyAnimation:
                {
                    ThornSpatialPropertyAnimationEvent spatial = (ThornSpatialPropertyAnimationEvent)eventData;
                    ThnValue spatialProperties = ValueOf(properties, "spatialprops");
                    if (!spatialProperties.IsNil)
                    {
                        ThnValue value = ValueOf(spatialProperties, "axisrot");
                        if (IsTable(value))
                        {
                            spatial.PropertyMask |= Bit(SpatialPropertyIndex.AxisRotation);
                            spatial.AxisRotationAngle = (float)ValueOf(value, 1).Number;
                            spatial.AxisRotationAxis = (Axis)ToInt32(ValueOf(value, 2).Number);
                        }

                        value = ValueOf(spatialProperties, "pos");
                        if (!value.IsNil)
                        {
                            spatial.PropertyMask |= Bit(SpatialPropertyIndex.Position);
                            spatial.TargetProperties.Transform.Translation = GetVector(value);
                        }

                        value = ValueOf(spatialProperties, "q_orient");
                        if (!value.IsNil)
                        {
                            spatial.PropertyMask |= Bit(SpatialPropertyIndex.Orientation);
                            spatial.TargetProperties.Orientation = GetQuaternion(value);
                            spatial.Flags |= ThornEventFlags.QuaternionOrientation;
                        }
                        else
                        {
                            value = ValueOf(spatialProperties, "orient");
                            if (!value.IsNil)
                            {
                                spatial.PropertyMask |= Bit(SpatialPropertyIndex.Orientation);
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
                        particleSystem.PropertyMask |= 1;
                    }
                    break;
                }

                case ThornEventType.StartAudioPropertyAnimation:
                {
                    ThornAudioPropertyAnimationEvent audio = (ThornAudioPropertyAnimationEvent)eventData;
                    audio.PropertyMask |= (uint)ReadAudioProperties(ValueOf(properties, "audioprops"), ref audio.TargetProperties);
                    break;
                }

                case ThornEventType.StartFogPropertyAnimation:
                {
                    ThornFogPropertyAnimationEvent fog = (ThornFogPropertyAnimationEvent)eventData;
                    ThnValue value = ValueOf(properties, "fogprops");
                    if (IsTable(value))
                    {
                        fog.PropertyMask = ReadFogProperties(value, ref fog.TargetProperties);
                    }
                    break;
                }

                case ThornEventType.StartReverbPropertyAnimation:
                {
                    ThornReverbPropertyAnimationEvent reverb = (ThornReverbPropertyAnimationEvent)eventData;
                    ThnValue value = ValueOf(properties, "reverbprops");
                    if (IsTable(value))
                    {
                        reverb.PropertyMask = ReadReverbProperties(value, ref reverb.TargetProperties);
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
