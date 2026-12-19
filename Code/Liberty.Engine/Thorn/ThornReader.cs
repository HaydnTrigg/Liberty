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

    private static readonly string[] s_eventTypeNames =
    [
        "UNDEFINED", "USER_EVENT", "SET_MONITOR", "START_SOUND", "START_LIGHT_PROPERTY_ANIM", "START_CAMERA_PROPERTY_ANIM",
        "START_SPATIAL_PROPERTY_ANIM", "START_IK", "START_PATH_MOTION", "ATTACH_ENTITY", "CONNECT_ENTITY", "START_MOTION", "USER",
        "START_PSYS", "START_PSYS_PROPERTY_ANIM", "START_AUDIO_PROPERTY_ANIM", "START_FOG_PROPERTY_ANIM", "START_REVERB_PROP_ANIM",
        "START_FLR_HEIGHT_ANIM", "SUBTITLE",
    ];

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
            foreach ((ThnValue key, ThnValue value) in found.Entries)
            {
                function(key, value);
            }
        }
    }

    private static bool Find(ThnValue table, string name, out double number)
    {
        ThnValue entry = ValueOf(table, name);
        number = entry.Number;
        return !entry.IsNil;
    }

    private static float ToSingle(double number) => (float)number;

    private static bool IsTrue(double number) => number != 0;

    private static Axis ToAxis(double number) => (Axis)ToUInt32(number);

    private static ThornTargetType ToTargetType(double number) => (ThornTargetType)ToUInt32(number);

    private static bool Read<T>(ThnValue table, string name, ref T value, Func<double, T> convert)
    {
        bool found = Find(table, name, out double number);
        value = found ? convert(number) : value;
        return found;
    }

    private static void Read<T, TProperty>(ThnValue table, string name, ref T value, Func<double, T> convert, ref PropertySet<TProperty> given,
        TProperty property) where TProperty : struct, Enum
    {
        if (Read(table, name, ref value, convert))
        {
            given.Add(property);
        }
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

    private static PropertySet<FogPropertyIndex> ReadFogProperties(ThnValue table, ref ThornFogProperties properties)
    {
        PropertySet<FogPropertyIndex> given = default;
        Read(table, "fogon", ref properties.FogOn, IsTrue, ref given, FogPropertyIndex.IsOn);
        Read(table, "fogtable", ref properties.FogTable, IsTrue, ref given, FogPropertyIndex.Table);
        ThnValue value = ValueOf(table, "fogcolor");
        if (!value.IsNil)
        {
            properties.FogColor = GetColor(value);
            given.Add(FogPropertyIndex.Color);
        }
        Read(table, "fogmode", ref properties.FogMode, number => (FogMode)ToUInt32(number), ref given, FogPropertyIndex.Mode);
        Read(table, "fogstart", ref properties.FogStart, ToSingle, ref given, FogPropertyIndex.Start);
        Read(table, "fogend", ref properties.FogEnd, ToSingle, ref given, FogPropertyIndex.End);
        Read(table, "fogdensity", ref properties.FogDensity, ToSingle, ref given, FogPropertyIndex.Density);
        return given;
    }

    private static void ReadLightColor(ThnValue table, string name, ref D3DColorValue color, ref PropertySet<LightPropertyIndex> given,
        LightPropertyIndex property)
    {
        ThnValue value = ValueOf(table, name);
        if (!value.IsNil)
        {
            Vector channels = GetVector(value);
            color = new D3DColorValue { R = channels.X, G = channels.Y, B = channels.Z, A = 1.0f };
            given.Add(property);
        }
    }

    private static PropertySet<LightPropertyIndex> ReadLightProperties(ThnValue table, ref ThornLightProperties properties)
    {
        ref D3DLight light = ref properties.D3DLight;
        PropertySet<LightPropertyIndex> given = default;

        Read(table, "on", ref properties.IsOn, IsTrue, ref given, LightPropertyIndex.IsOn);
        Read(table, "infinite", ref properties.Infinite, IsTrue, ref given, LightPropertyIndex.Infinite);

        ThnValue value = ValueOf(table, "color");
        if (!value.IsNil)
        {
            properties.Color = GetColor(value);
            given.Add(LightPropertyIndex.Color);
        }

        ReadLightColor(table, "diffuse", ref light.Diffuse, ref given, LightPropertyIndex.Diffuse);
        ReadLightColor(table, "specular", ref light.Specular, ref given, LightPropertyIndex.Specular);
        ReadLightColor(table, "ambient", ref light.Ambient, ref given, LightPropertyIndex.Ambient);

        value = ValueOf(table, "direction");
        if (!value.IsNil)
        {
            properties.Direction = GetVector(value);
            given.Add(LightPropertyIndex.Direction);
        }

        value = ValueOf(table, "atten");
        if (!value.IsNil)
        {
            Vector attenuation = GetVector(value);
            light.ConstantAttenuation = attenuation.X;
            light.LinearAttenuation = attenuation.Y;
            light.QuadraticAttenuation = attenuation.Z;
            given.Add(LightPropertyIndex.Attenuation);
        }

        Read(table, "type", ref light.Type, number => (LightType)ToInt32(number), ref given, LightPropertyIndex.Type);
        if (Read(table, "range", ref properties.Range, ToSingle))
        {
            light.Range = properties.Range;
            given.Add(LightPropertyIndex.Range);
        }
        if (Read(table, "cutoff", ref properties.Cutoff, ToSingle))
        {
            light.Phi = properties.Cutoff * MathConstants.DegreesToRadians;
            given.Add(LightPropertyIndex.Cutoff);
        }
        if (Read(table, "theta", ref light.Theta, ToSingle))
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
        Read(table, "env", ref properties.Environment, number => (EaxEnvironment)ToUInt32(number), ref given, ReverbPropertyIndex.Environment);
        Read(table, "vol", ref properties.Volume, ToSingle, ref given, ReverbPropertyIndex.Volume);
        Read(table, "decay", ref properties.Decay, ToSingle, ref given, ReverbPropertyIndex.Decay);
        Read(table, "damping", ref properties.Damping, ToSingle, ref given, ReverbPropertyIndex.Damping);
        return given;
    }

    private static PropertySet<AudioPropertyIndex> ReadAudioProperties(ThnValue table, ref ThornAudioProperties properties)
    {
        PropertySet<AudioPropertyIndex> given = default;
        Read(table, "attenuation", ref properties.Attenuation, ToSingle, ref given, AudioPropertyIndex.Attenuation);
        Read(table, "pan", ref properties.Pan, ToSingle, ref given, AudioPropertyIndex.Pan);
        Read(table, "dmin", ref properties.MinimumDistance, ToSingle, ref given, AudioPropertyIndex.MinimumDistance);
        Read(table, "dmax", ref properties.MaximumDistance, ToSingle, ref given, AudioPropertyIndex.MaximumDistance);
        Read(table, "ain", ref properties.InsideConeAngle, ToUInt32, ref given, AudioPropertyIndex.InsideConeAngle);
        Read(table, "aout", ref properties.OutsideConeAngle, ToUInt32, ref given, AudioPropertyIndex.OutsideConeAngle);
        Read(table, "atout", ref properties.OutsideConeAttenuation, ToSingle, ref given, AudioPropertyIndex.OutsideConeAttenuation);
        Read(table, "rmix", ref properties.ReverbMix, ToSingle, ref given, AudioPropertyIndex.ReverbMix);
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
        Read(table, "target_type", ref ikEvent.TargetType, ToTargetType);
        Read(table, "count_to_root", ref ikEvent.CountToRoot, ToUInt32);
        Read(table, "damping", ref ikEvent.DampingFactor, ToSingle);
        Read(table, "up", ref ikEvent.UpAxis, ToAxis);
        Read(table, "front", ref ikEvent.FrontAxis, ToAxis);
        Read(table, "point_at", ref ikEvent.PointAt, IsTrue);
        Read(table, "move_to", ref ikEvent.MoveTo, IsTrue);
        Read(table, "transition_duration", ref ikEvent.TransitionDuration, ToSingle);
    }

    private static string EventTypeName(uint type) => type < s_eventTypeNames.Length ? s_eventTypeNames[type] : "<out of range>";

    private sealed class Parser(ThornPlayer player)
    {
        private readonly Dictionary<string, ThornEntity> _entities = new(StringComparer.Ordinal);

        public void ReadEntity(ThnValue key, ThnValue table)
        {
            ThnValue value = ValueOf(table, "type");
            if (!IsTable(table) || value.IsNil)
            {
                return;
            }

            ThornEntityType type = (ThornEntityType)ToInt32(value.Number);
            ThornEntity? entity = type switch
            {
                ThornEntityType.ParticleSystem => new ThornParticleSystemEntity(),
                ThornEntityType.Compound or ThornEntityType.Deformable => new ThornCompoundEntity(),
                ThornEntityType.Marker or ThornEntityType.Hardpoint => new ThornEntity(),
                ThornEntityType.Sound => new ThornSoundEntity(),
                ThornEntityType.Camera or ThornEntityType.Monitor => new ThornCameraEntity(),
                ThornEntityType.Light => new ThornLightEntity(),
                ThornEntityType.Scene or ThornEntityType.SubScene => new ThornSceneEntity(),
                ThornEntityType.MotionPath => new ThornMotionPathEntity(),
                _ => null,
            };
            if (entity == null)
            {
                return;
            }

            uint flags = ToUInt32(ValueOf(table, "flags").Number);
            entity.EntityType = type;
            entity.IsReference = (flags & ReferenceEntityFlag) != 0;
            entity.LitAmbient = (flags & LitAmbientEntityFlag) != 0;
            entity.LitDynamic = (flags & LitDynamicEntityFlag) != 0;
            entity.Is3DSound = (flags & SpatialSoundEntityFlag) != 0;

            value = ValueOf(table, "entity_name");
            entity.Label = ToText(IsString(value) ? value : key);

            value = ValueOf(table, "template_name");
            if (ToText(value) is string name)
            {
                entity.TemplateName = name == "NULL" ? "" : name;
            }

            Read(table, "lt_grp", ref entity.LightGroup, number => unchecked((byte)ToInt32(number)));
            Read(table, "srt_grp", ref entity.SortGroup, number => unchecked((sbyte)ToInt32(number)));
            byte userFlags = 0;
            Read(table, "usr_flg", ref userFlags, number => unchecked((byte)ToInt32(number)));
            entity.IsStarSphere = (userFlags & 1) != 0;
            entity.IsBackdrop = (userFlags & 2) != 0;

            bool read = !entity.IsReference;
            switch (entity)
            {
                case ThornParticleSystemEntity particleSystem:
                    entity.TemplateName ??= entity.Label;
                    if (read)
                    {
                        Read(ValueOf(table, "psysprops"), "sparam", ref particleSystem.Parameter, ToSingle);
                    }
                    break;
                case ThornCompoundEntity compound:
                    entity.TemplateName ??= entity.Label;
                    if (read)
                    {
                        Read(ValueOf(table, "compoundprops"), "floor_height", ref compound.FloorHeight, ToSingle);
                    }
                    break;
                case ThornSoundEntity sound:
                    value = ValueOf(table, "audioprops");
                    if (entity.TemplateName == null && IsTable(value))
                    {
                        entity.TemplateName = GetString(value, "archetype");
                    }
                    if (read)
                    {
                        ReadAudioProperties(value, ref sound.Properties);
                    }
                    break;
                case ThornCameraEntity camera when read && type == ThornEntityType.Camera:
                    value = ValueOf(table, "cameraprops");
                    Read(value, "fovh", ref camera.Properties.HorizontalFov, ToSingle);
                    Read(value, "hvaspect", ref camera.Properties.AspectRatio, ToSingle);
                    Read(value, "nearplane", ref camera.Properties.NearPlane, ToSingle);
                    Read(value, "farplane", ref camera.Properties.FarPlane, ToSingle);
                    break;
                case ThornLightEntity light when read:
                    value = ValueOf(table, "lightprops");
                    if (IsTable(value) && !ReadLightProperties(value, ref light.Properties).Contains(LightPropertyIndex.Type))
                    {
                        ThornUtilities.ComputeD3DLight(light.Properties, ref light.Properties.D3DLight);
                    }
                    break;
                case ThornSceneEntity scene when read && type == ThornEntityType.Scene:
                    value = ValueOf(table, "ambient");
                    if (!value.IsNil)
                    {
                        scene.Properties.Ambient = GetColor(value);
                    }
                    Read(table, "up", ref scene.Properties.UpAxis, ToAxis);
                    Read(table, "front", ref scene.Properties.FrontAxis, ToAxis);
                    ReadFogProperties(table, ref scene.Properties.Fog);
                    break;
                case ThornMotionPathEntity motionPath when read:
                    value = ValueOf(table, "pathprops");
                    if (IsTable(value))
                    {
                        ReadPathProperties(value, ref motionPath.Properties);
                    }
                    break;
            }

            value = ValueOf(table, "spatialprops");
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

            player.AddEntity(entity);
            if (entity.Label != null)
            {
                _entities[entity.Label] = entity;
            }
            ForEach(ValueOf(table, "userprops"), (name, text) =>
            {
                if (!text.IsNil && !name.IsNil && IsString(text) && ToText(name) is string key && ToText(text) is string userString)
                {
                    entity.UserStrings[key] = userString;
                }
            });
        }

        public void ReadEvent(ThnValue key, ThnValue table)
        {
            if (!IsTable(table))
            {
                return;
            }

            ThornEventType type = (ThornEventType)ToUInt32(ValueOf(table, 2).Number);
            ThnValue entities = ValueOf(table, 3);
            if (type == ThornEventType.Undefined || !IsTable(entities))
            {
                return;
            }

            ThornEntity? entity = FindNamedEntity(entities, 1, out _);
            ThornEntity? targetEntity = FindNamedEntity(entities, 2, out bool named);
            if (targetEntity == null && named)
            {
                Log.Warning($"THORN: Failed to create event of type {(uint)type}({EventTypeName((uint)type)}).  Secondary entity not found.");
            }
            if (entity == null)
            {
                return;
            }

            if (type == ThornEventType.StartPathAnimation)
            {
                if (targetEntity != null && targetEntity.EntityType is > ThornEntityType.Invalid and <= ThornEntityType.Hardpoint)
                {
                    type = ThornEventType.AttachEntity;
                }
            }
            else if (type == OldEventStart)
            {
                type = entity.EntityType == ThornEntityType.Sound ? ThornEventType.StartSound : ThornEventType.StartMotion;
            }

            ThornEvent? scriptEvent = ThornEvent.Create(type, entity, targetEntity);
            if (scriptEvent == null)
            {
                return;
            }
            scriptEvent.EventTime = ToUInt32(ValueOf(table, 1).Number * 1000.0);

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

                Read(properties, "flags", ref flags, ToUInt32);
                scriptEvent.UseScriptDuration = (flags & UseScriptDurationFlag) != 0;
                Read(properties, "event_flags", ref scriptEvent.EventFlags, ToUInt32);

                value = ValueOf(properties, "param_curve");
                if (IsTable(value))
                {
                    ReadParameterCurve(scriptEvent, value);
                }

                Read(properties, "pcurve_period", ref scriptEvent.ParameterCurvePeriod, ToInt32);
            }

            if (type == ThornEventType.StartSound && (flags & SpatialSoundFlag) != 0)
            {
                entity.Is3DSound = true;
                entity.LitAmbient = true;
            }

            if (type == ThornEventType.StartIK && scriptEvent.EventTime == 0)
            {
                scriptEvent.EventTime = 1;
            }

            ReadEventProperties(scriptEvent, properties, entity, flags);
            player.AddEvent(scriptEvent);
        }

        private ThornEntity? FindNamedEntity(ThnValue entities, uint index, out bool named)
        {
            ThnValue name = ValueOf(entities, index);
            named = !name.IsNil;
            return named && ToText(name) is string text ? _entities.GetValueOrDefault(text) : null;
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

        private static void ReadEventProperties(ThornEvent eventData, ThnValue properties, ThornEntity? entity, uint flags)
        {
            bool hasProperties = IsTable(properties);
            switch (eventData)
            {
                case ThornIKEvent ikEvent:
                    if (hasProperties)
                    {
                        ReadIKProperties(ikEvent, properties);
                    }
                    break;

                case ThornMotionEvent motion:
                    if (hasProperties)
                    {

                        ThnValue value = ValueOf(properties, "animation");
                        motion.ScriptName = IsString(value) ? ToText(value) : null;

                        value = ValueOf(properties, "locked_bone");
                        motion.LockedBone = IsString(value) ? ToText(value) : null;

                        Read(properties, "start_time", ref motion.StartTime, ToSingle);
                        Read(properties, "trans_time", ref motion.TransitionDuration, ToSingle);
                        Read(properties, "time_scale", ref motion.TimeScale, ToSingle);
                        Read(properties, "weight", ref motion.Weight, ToSingle);

                        value = ValueOf(properties, "loop");
                        motion.Loop = (flags & LoopMotionFlag) != 0 || (!value.IsNil && value.Number > 0);

                        if (entity != null && entity.EntityType == ThornEntityType.Compound)
                        {
                            Read(properties, "trans_scale", ref motion.TranslationScale, ToSingle);
                        }
                        else
                        {
                            Read(properties, "heading", ref motion.Heading, ToSingle);
                        }
                    }
                    break;

                case ThornSoundEvent sound:
                {
                    sound.Loop = (flags & LoopSoundFlag) != 0;
                    sound.StartTime = 0;
                    Read(properties, "start_time", ref sound.StartTime, ToUInt32);
                    break;
                }

                case ThornPathAnimationEvent path:
                    if (hasProperties)
                    {
                        path.UpdatePosition = (flags & UpdatePositionFlag) != 0;
                        path.UpdateOrientation = (flags & UpdateOrientationFlag) != 0;
                        path.LookAtEntity = (flags & LookAtEntityFlag) != 0;
                        Read(properties, "start_percent", ref path.StartPercent, ToSingle);
                        Read(properties, "percent1", ref path.StartPercent, ToSingle);
                        Read(properties, "stop_percent", ref path.StopPercent, ToSingle);
                        Read(properties, "percent2", ref path.StopPercent, ToSingle);
                        Read(properties, "up", ref path.UpAxis, ToAxis);
                        Read(properties, "front", ref path.FrontAxis, ToAxis);

                        ThnValue value = ValueOf(properties, "offset");
                        if (!value.IsNil)
                        {
                            path.Offset = GetVector(value);
                        }
                    }
                    break;

                case ThornAttachEntityEvent attach:
                    if (hasProperties)
                    {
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
                        Read(properties, "target_type", ref attach.TargetType, ToTargetType);
                        Read(properties, "up", ref attach.UpAxis, ToAxis);
                        Read(properties, "front", ref attach.FrontAxis, ToAxis);
                    }
                    break;

                case ThornConnectHardpointsEvent connect:
                    if (hasProperties)
                    {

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

                case ThornLightPropertyAnimationEvent light:
                {
                    ThnValue value = ValueOf(properties, "lightprops");
                    if (IsTable(value))
                    {
                        light.AnimatedProperties = ReadLightProperties(value, ref light.TargetProperties);
                        ConvertLightProperties(light);
                    }
                    break;
                }

                case ThornCameraPropertyAnimationEvent camera:
                {
                    ThnValue cameraProperties = ValueOf(properties, "cameraprops");
                    if (IsTable(cameraProperties))
                    {
                        if (Read(cameraProperties, "fovh", ref camera.TargetProperties.HorizontalFov, ToSingle))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.HorizontalFov);
                        }
                        if (Read(cameraProperties, "aspect", ref camera.TargetProperties.NearPlane, ToSingle))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.Near);
                        }
                        if (Read(cameraProperties, "near", ref camera.TargetProperties.FarPlane, ToSingle))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.Far);
                        }
                        if (Read(cameraProperties, "far", ref camera.TargetProperties.AspectRatio, ToSingle))
                        {
                            camera.AnimatedProperties.Add(CameraPropertyIndex.Aspect);
                        }
                    }
                    break;
                }

                case ThornSpatialPropertyAnimationEvent spatial:
                {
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
                    Read(properties, "target_type", ref spatial.TargetType, ToTargetType);
                    if (!spatial.QuaternionOrientation)
                    {
                        spatial.TargetProperties.Orientation = new Quaternion(spatial.TargetProperties.Transform.Orientation);
                    }
                    break;
                }

                case ThornSubSceneEvent subScene:
                {
                    subScene.StartTime = 0;
                    Read(properties, "start_time", ref subScene.StartTime, ToSingle);
                    break;
                }

                case ThornParticleSystemPropertyAnimationEvent particleSystem:
                {
                    if (Read(ValueOf(properties, "psysprops"), "sparam", ref particleSystem.TargetParameter, ToSingle))
                    {
                        particleSystem.AnimatesParameter = true;
                    }
                    break;
                }

                case ThornAudioPropertyAnimationEvent audio:
                {
                    audio.AnimatedProperties = ReadAudioProperties(ValueOf(properties, "audioprops"), ref audio.TargetProperties);
                    break;
                }

                case ThornFogPropertyAnimationEvent fog:
                {
                    ThnValue value = ValueOf(properties, "fogprops");
                    if (IsTable(value))
                    {
                        fog.AnimatedProperties = ReadFogProperties(value, ref fog.TargetProperties);
                    }
                    break;
                }

                case ThornReverbPropertyAnimationEvent reverb:
                {
                    ThnValue value = ValueOf(properties, "reverbprops");
                    if (IsTable(value))
                    {
                        reverb.AnimatedProperties = ReadReverbProperties(value, ref reverb.TargetProperties);
                    }
                    break;
                }

                case ThornFloorHeightAnimationEvent floorHeight:
                {
                    Read(properties, "floor_height", ref floorHeight.FloorHeight, ToSingle);
                    if (GetString(properties, "target_part") is string targetPart)
                    {
                        floorHeight.TargetPart = targetPart;
                    }
                    Read(properties, "target_type", ref floorHeight.TargetType, ToTargetType);
                    break;
                }
            }
        }
    }
}
