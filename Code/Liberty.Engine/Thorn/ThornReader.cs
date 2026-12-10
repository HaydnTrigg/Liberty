using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public static class ThornReader
{
    private const uint OldEventStart = 23;

    private static readonly string[] CameraPropertyNames = ["fovh", "aspect", "near", "far"];

    private static readonly string[] LightPropertyNames =
        ["color", "direction", "range", "cutoff", "on", "infinite", "atten", "theta", "type", "specular", "ambient", "diffuse"];

    private static readonly string[] AudioPropertyNames = ["attenuation", "pan", "dmin", "dmax", "ain", "aout", "atout", "rmix"];

    private static readonly string[] FogPropertyNames = ["fogon", "fogtable", "fogcolor", "fogmode", "fogstart", "fogend", "fogdensity"];

    private static readonly string[] ReverbPropertyNames = ["env", "vol", "decay", "damping"];

    private static readonly string[] EventTypeNames =
    [
        "UNDEFINED", "USER_EVENT", "SET_MONITOR", "START_SOUND", "START_LIGHT_PROPERTY_ANIM", "START_CAMERA_PROPERTY_ANIM",
        "START_SPATIAL_PROPERTY_ANIM", "START_IK", "START_PATH_MOTION", "ATTACH_ENTITY", "CONNECT_ENTITY", "START_MOTION", "USER",
        "START_PSYS", "START_PSYS_PROPERTY_ANIM", "START_AUDIO_PROPERTY_ANIM", "START_FOG_PROPERTY_ANIM", "START_REVERB_PROP_ANIM",
        "START_FLR_HEIGHT_ANIM", "SUBTITLE",
    ];

    private static readonly Dictionary<string, int> EntityIndex = new(StringComparer.Ordinal);

    public static bool Read(ThnTable globals, ThornPlayer player, IUserEventStrings? strings, out uint duration)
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

        Parser parser = new(player, strings, duration);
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

    private static ThnValue Field(ThnValue table, string name) => table.Table is ThnTable found ? found[name] : default;

    private static ThnValue Field(ThnValue table, uint index) => table.Table is ThnTable found ? found[(double)index] : default;

    private static bool IsTable(ThnValue value) => value.Kind == ThnKind.Table;

    private static bool IsString(ThnValue value) => value.Kind is ThnKind.String or ThnKind.Number;

    private static string? ToText(ThnValue value) => value.Kind == ThnKind.Number ? CNumbers.FormatG(value.Number, 16, 2) : value.String;

    private static int ToInt32(double number) => CNumbers.LegacyFtol(number);

    private static uint ToUInt32(double number) => unchecked((uint)CNumbers.LegacyFtol(number));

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
        ThnValue field = Field(table, name);
        number = field.Number;
        return !field.IsNil;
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

    private static bool GetValue(ref byte value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? unchecked((byte)ToInt32(number)) : value;
        return found;
    }

    private static bool GetValue(ref sbyte value, ThnValue table, string name)
    {
        bool found = Find(table, name, out double number);
        value = found ? unchecked((sbyte)ToInt32(number)) : value;
        return found;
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
        for (uint i = 1; i <= 3; i++)
        {
            if (Field(table, i).IsNil)
            {
                return default;
            }
        }
        return new Vector((float)Field(table, 1).Number, (float)Field(table, 2).Number, (float)Field(table, 3).Number);
    }

    private static Quaternion GetQuaternion(ThnValue table)
    {
        for (uint i = 1; i <= 4; i++)
        {
            if (Field(table, i).IsNil)
            {
                return default;
            }
        }
        return new Quaternion((float)Field(table, 1).Number, (float)Field(table, 2).Number, (float)Field(table, 3).Number,
            (float)Field(table, 4).Number);
    }

    private static LightRgb GetColor(ThnValue table)
    {
        Vector vector = GetVector(table);
        return new LightRgb { R = CRuntime.Truncate(vector.X), G = CRuntime.Truncate(vector.Y), B = CRuntime.Truncate(vector.Z) };
    }

    private static void GetOrientation(ref Matrix3 orientation, ThnValue table)
    {
        ThnValue row = Field(table, 1);
        if (!row.IsNil)
        {
            orientation.SetI(GetVector(row));
        }
        row = Field(table, 2);
        if (!row.IsNil)
        {
            orientation.SetJ(GetVector(row));
        }
        row = Field(table, 3);
        if (!row.IsNil)
        {
            orientation.SetK(GetVector(row));
        }
    }

    private static string? GetString(ThnValue table, string name)
    {
        ThnValue field = Field(table, name);
        return field.IsNil ? null : ToText(field);
    }

    private static uint Bit<T>(T index) where T : Enum => 1u << Convert.ToInt32(index);

    private static uint ReadFogProperties(ThnValue table, ref ThornFogProperties props)
    {
        uint given = 0;
        if (GetValue(ref props.FogOn, table, FogPropertyNames[(int)FogPropertyIndex.On]))
        {
            given |= Bit(FogPropertyIndex.On);
        }
        if (GetValue(ref props.FogTable, table, FogPropertyNames[(int)FogPropertyIndex.Table]))
        {
            given |= Bit(FogPropertyIndex.Table);
        }
        ThnValue value = Field(table, FogPropertyNames[(int)FogPropertyIndex.Color]);
        if (!value.IsNil)
        {
            props.FogColor = GetColor(value);
            given |= Bit(FogPropertyIndex.Color);
        }
        if (GetValue(ref props.FogMode, table, FogPropertyNames[(int)FogPropertyIndex.Mode]))
        {
            given |= Bit(FogPropertyIndex.Mode);
        }
        if (GetValue(ref props.FogStart, table, FogPropertyNames[(int)FogPropertyIndex.Start]))
        {
            given |= Bit(FogPropertyIndex.Start);
        }
        if (GetValue(ref props.FogEnd, table, FogPropertyNames[(int)FogPropertyIndex.End]))
        {
            given |= Bit(FogPropertyIndex.End);
        }
        if (GetValue(ref props.FogDensity, table, FogPropertyNames[(int)FogPropertyIndex.Density]))
        {
            given |= Bit(FogPropertyIndex.Density);
        }
        return given;
    }

    private static bool ReadLightColor(ThnValue table, LightPropertyIndex property, ref D3DColorValue color)
    {
        ThnValue value = Field(table, LightPropertyNames[(int)property]);
        if (value.IsNil)
        {
            return false;
        }
        Vector vector = GetVector(value);
        color.R = vector.X;
        color.G = vector.Y;
        color.B = vector.Z;
        color.A = 1.0f;
        return true;
    }

    private static uint ReadLightProperties(ThnValue table, ref ThornLightProperties props)
    {
        ref D3DLight light = ref props.D3DLight;
        uint given = 0;

        if (GetValue(ref props.On, table, LightPropertyNames[(int)LightPropertyIndex.On]))
        {
            given |= Bit(LightPropertyIndex.On);
        }
        if (GetValue(ref props.Infinite, table, LightPropertyNames[(int)LightPropertyIndex.Infinite]))
        {
            given |= Bit(LightPropertyIndex.Infinite);
        }

        ThnValue value = Field(table, LightPropertyNames[(int)LightPropertyIndex.Color]);
        if (!value.IsNil)
        {
            props.Color = GetColor(value);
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

        value = Field(table, LightPropertyNames[(int)LightPropertyIndex.Direction]);
        if (!value.IsNil)
        {
            props.Direction = GetVector(value);
            given |= Bit(LightPropertyIndex.Direction);
        }

        value = Field(table, LightPropertyNames[(int)LightPropertyIndex.Attenuation]);
        if (!value.IsNil)
        {
            Vector attenuation = GetVector(value);
            light.Attenuation0 = attenuation.X;
            light.Attenuation1 = attenuation.Y;
            light.Attenuation2 = attenuation.Z;
            given |= Bit(LightPropertyIndex.Attenuation);
        }

        if (GetValue(ref light.Type, table, LightPropertyNames[(int)LightPropertyIndex.Type]))
        {
            given |= Bit(LightPropertyIndex.Type);
        }
        if (GetValue(ref props.Range, table, LightPropertyNames[(int)LightPropertyIndex.Range]))
        {
            light.Range = props.Range;
            given |= Bit(LightPropertyIndex.Range);
        }
        if (GetValue(ref props.Cutoff, table, LightPropertyNames[(int)LightPropertyIndex.Cutoff]))
        {
            light.Phi = props.Cutoff * MathConstants.DegreesToRadians;
            given |= Bit(LightPropertyIndex.Cutoff);
        }
        if (GetValue(ref light.Theta, table, LightPropertyNames[(int)LightPropertyIndex.Theta]))
        {
            light.Theta *= MathConstants.DegreesToRadians;
            given |= Bit(LightPropertyIndex.Theta);
        }
        return given;
    }

    private static void ConvertLightProperties(ThornLightPropertyAnimEvent light)
    {
        ref D3DLight d3dLight = ref light.TargetProps.D3DLight;

        if ((light.PropertyMask & Bit(LightPropertyIndex.Color)) != 0)
        {
            d3dLight.Diffuse.R = light.TargetProps.Color.R * (1.0f / 255.0f);
            d3dLight.Diffuse.G = light.TargetProps.Color.G * (1.0f / 255.0f);
            d3dLight.Diffuse.B = light.TargetProps.Color.B * (1.0f / 255.0f);
            d3dLight.Diffuse.A = 1.0f;
            light.PropertyMask |= Bit(LightPropertyIndex.Diffuse);
        }

        if ((light.PropertyMask & Bit(LightPropertyIndex.Infinite)) != 0)
        {
            d3dLight.Type = light.TargetProps.Infinite != 0 ? D3DLightType.Directional : D3DLightType.Spot;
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

    private static uint ReadReverbProperties(ThnValue table, ref ThornReverbProperties props)
    {
        uint given = 0;
        if (GetValue(ref props.Environment, table, ReverbPropertyNames[(int)ReverbPropertyIndex.Environment]))
        {
            given |= Bit(ReverbPropertyIndex.Environment);
        }
        if (GetValue(ref props.Volume, table, ReverbPropertyNames[(int)ReverbPropertyIndex.Volume]))
        {
            given |= Bit(ReverbPropertyIndex.Volume);
        }
        if (GetValue(ref props.Decay, table, ReverbPropertyNames[(int)ReverbPropertyIndex.Decay]))
        {
            given |= Bit(ReverbPropertyIndex.Decay);
        }
        if (GetValue(ref props.Damping, table, ReverbPropertyNames[(int)ReverbPropertyIndex.Damping]))
        {
            given |= Bit(ReverbPropertyIndex.Damping);
        }
        return given;
    }

    private static uint ReadAudioProperties(ThnValue table, ref ThornAudioProperties props)
    {
        uint given = 0;
        if (GetValue(ref props.Attenuation, table, AudioPropertyNames[(int)AudioPropertyIndex.Attenuation]))
        {
            given |= Bit(AudioPropertyIndex.Attenuation);
        }
        if (GetValue(ref props.Pan, table, AudioPropertyNames[(int)AudioPropertyIndex.Pan]))
        {
            given |= Bit(AudioPropertyIndex.Pan);
        }
        if (GetValue(ref props.DMin, table, AudioPropertyNames[(int)AudioPropertyIndex.DMin]))
        {
            given |= Bit(AudioPropertyIndex.DMin);
        }
        if (GetValue(ref props.DMax, table, AudioPropertyNames[(int)AudioPropertyIndex.DMax]))
        {
            given |= Bit(AudioPropertyIndex.DMax);
        }
        if (GetValue(ref props.AIn, table, AudioPropertyNames[(int)AudioPropertyIndex.AIn]))
        {
            given |= Bit(AudioPropertyIndex.AIn);
        }
        if (GetValue(ref props.AOut, table, AudioPropertyNames[(int)AudioPropertyIndex.AOut]))
        {
            given |= Bit(AudioPropertyIndex.AOut);
        }
        if (GetValue(ref props.AtOut, table, AudioPropertyNames[(int)AudioPropertyIndex.AtOut]))
        {
            given |= Bit(AudioPropertyIndex.AtOut);
        }
        if (GetValue(ref props.RMix, table, AudioPropertyNames[(int)AudioPropertyIndex.RMix]))
        {
            given |= Bit(AudioPropertyIndex.RMix);
        }
        return given;
    }

    private static void ReadParamCurve(ThornEvent scriptEvent, ThnValue table)
    {
        ThnValue clsid = Field(table, "CLSID");
        ThnValue points = Field(table, "points");
        if (clsid.IsNil || points.IsNil)
        {
            return;
        }

        string? name = ToText(clsid);
        if (name == null)
        {
            return;
        }

        ParamCurve? curve = ThornCurveTypes.Create(name);
        if (curve == null)
        {
            Log.Warning($"THORN: Unable to create param curve {name}.");
            return;
        }

        scriptEvent.ParamCurve = curve;
        uint i = 1;
        ThnValue point = Field(points, i);
        while (!point.IsNil)
        {
            ThnValue time = Field(point, 1);
            ThnValue value = Field(point, 2);
            float inTangent = (float)Field(point, 3).Number;
            float outTangent = (float)Field(point, 4).Number;
            if (!time.IsNil)
            {
                curve.AddKey((float)time.Number, (float)value.Number, inTangent, outTangent);
            }
            i++;
            point = Field(points, i);
        }
    }

    private static void ReadIKProperties(ThornIKEvent ik, ThnValue table)
    {
        ThnValue value = Field(table, "end_effector");
        if (!value.IsNil)
        {
            ik.EndEffector = ToText(value);
        }
        value = Field(table, "target_part");
        if (!value.IsNil)
        {
            ik.TargetPart = ToText(value);
        }
        GetValue(ref ik.TargetType, table, "target_type");
        GetValue(ref ik.IKId, table, "ik_id");
        GetValue(ref ik.CountToRoot, table, "count_to_root");
        GetValue(ref ik.DampingFactor, table, "damping");
        ik.Up = GetAxis(table, "up", (uint)ik.Up);
        ik.Front = GetAxis(table, "front", (uint)ik.Front);
        GetValue(ref ik.PointAt, table, "point_at");
        GetValue(ref ik.MoveTo, table, "move_to");
        GetValue(ref ik.TransitionDuration, table, "transition_duration");
    }

    private static int FindNamedEntity(ThnValue entities, uint index, out bool named)
    {
        ThnValue name = Field(entities, index);
        named = !name.IsNil;
        if (named && ToText(name) is string text && EntityIndex.TryGetValue(text, out int id))
        {
            return id;
        }
        return ThornEntity.InvalidIndex;
    }

    private static string EventTypeName(uint type) => type < EventTypeNames.Length ? EventTypeNames[type] : "<out of range>";

    private sealed class Parser(ThornPlayer player, IUserEventStrings? strings, uint scriptDuration)
    {
        private int currentEntity = ThornEntity.InvalidIndex;

        public void ReadEntity(ThnValue key, ThnValue table)
        {
            ThnValue value = Field(table, "type");
            if (!IsTable(table) || value.IsNil)
            {
                return;
            }

            ThornEntity data = new()
            {
                Orientation = Matrix3.Identity,
                EntityType = (ThornEntityType)ToInt32(value.Number),
                Flags = ToUInt32(Field(table, "flags").Number),
            };

            value = Field(table, "entity_name");
            data.Label = ToText(IsString(value) ? value : key);

            value = Field(table, "template_name");
            if (IsString(value))
            {
                string name = ToText(value)!;
                data.TemplateName = name == "NULL" ? "" : name;
            }

            GetValue(ref data.LightGroup, table, "lt_grp");
            GetValue(ref data.SortGroup, table, "srt_grp");
            GetValue(ref data.UserFlag, table, "usr_flg");

            switch (data.EntityType)
            {
                case ThornEntityType.PSys:
                {
                    data.TemplateName ??= data.Label;
                    ThornPSysEntity psys = new();
                    GetValue(ref psys.SParam, Field(table, "psysprops"), "sparam");
                    AddEntity(psys, data, table);
                    break;
                }
                case ThornEntityType.Compound:
                case ThornEntityType.Deformable:
                {
                    data.TemplateName ??= data.Label;
                    ThornCompoundEntity compound = new();
                    GetValue(ref compound.FloorHeight, Field(table, "compoundprops"), "floor_height");
                    AddEntity(compound, data, table);
                    break;
                }
                case ThornEntityType.Marker:
                case ThornEntityType.Hardpoint:
                    AddEntity(new ThornEntity(), data, table);
                    break;
                case ThornEntityType.Sound:
                {
                    value = Field(table, "audioprops");
                    if (data.TemplateName == null && IsTable(value))
                    {
                        data.TemplateName = GetString(value, "archetype");
                    }
                    ThornSoundEntity sound = new();
                    sound.Props.DMin = 1.0f;
                    sound.Props.DMax = 1.0e9f;
                    sound.Props.AIn = 360;
                    sound.Props.AOut = 360;
                    ReadAudioProperties(value, ref sound.Props);
                    AddEntity(sound, data, table);
                    break;
                }
                case ThornEntityType.Camera:
                case ThornEntityType.Monitor:
                {
                    ThornCameraEntity camera = new();
                    camera.Props.HFov = 60;
                    camera.Props.NearPlane = 0.1f;
                    camera.Props.FarPlane = 100000;
                    camera.Props.HvAspect = 4.0f / 3.0f;

                    value = Field(table, "cameraprops");
                    GetValue(ref camera.Props.HFov, value, "fovh");
                    GetValue(ref camera.Props.HvAspect, value, "hvaspect");
                    GetValue(ref camera.Props.NearPlane, value, "nearplane");
                    GetValue(ref camera.Props.FarPlane, value, "farplane");
                    AddEntity(camera, data, table);
                    break;
                }
                case ThornEntityType.Light:
                {
                    ThornLightEntity light = new();
                    ThornUtil.InitLight(ref light.Props);

                    value = Field(table, "lightprops");
                    if (IsTable(value))
                    {
                        uint given = ReadLightProperties(value, ref light.Props);

                        if ((given & Bit(LightPropertyIndex.Type)) == 0)
                        {
                            ThornUtil.ComputeD3DLight(light.Props, ref light.Props.D3DLight);
                        }
                    }
                    AddEntity(light, data, table);
                    break;
                }
                case ThornEntityType.Scene:
                case ThornEntityType.SubScene:
                {
                    ThornSceneEntity scene = new();
                    scene.Props.Duration = scriptDuration;

                    float startTime = 0;
                    GetValue(ref startTime, table, "start_time");
                    scene.Props.StartTime = ToUInt32(startTime * 1000.0f);

                    value = Field(table, "ambient");
                    if (!value.IsNil)
                    {
                        scene.Props.Ambient = GetColor(value);
                    }

                    scene.Props.Up = GetAxis(table, "up", (uint)Axis.Undefined);
                    scene.Props.Front = GetAxis(table, "front", (uint)Axis.Undefined);

                    ReadFogProperties(table, ref scene.Props.Fog);
                    AddEntity(scene, data, table);
                    break;
                }
                case ThornEntityType.MotionPath:
                {
                    ThornMotionPathEntity motionPath = new();
                    value = Field(table, "pathprops");
                    if (IsTable(value))
                    {
                        ReadPathProperties(value, ref motionPath.Props);
                    }
                    AddEntity(motionPath, data, table);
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

            uint type = ToUInt32(Field(table, 2).Number);
            ThornEvent scriptEvent = new() { EventTime = ToUInt32(Field(table, 1).Number * 1000.0) };

            ThnValue entities = Field(table, 3);
            if (type == (uint)ThornEventType.Undefined || !IsTable(entities))
            {
                return;
            }

            ThornEntity? entity1 = null;
            ThornEntity? entity2 = null;

            scriptEvent.EntityIndex1 = FindNamedEntity(entities, 1, out bool named);
            if (scriptEvent.EntityIndex1 != ThornEntity.InvalidIndex)
            {
                entity1 = player.GetEntityData(scriptEvent.EntityIndex1);
            }

            scriptEvent.EntityIndex2 = FindNamedEntity(entities, 2, out named);
            if (scriptEvent.EntityIndex2 != ThornEntity.InvalidIndex)
            {
                entity2 = player.GetEntityData(scriptEvent.EntityIndex2);
            }
            else if (named)
            {
                Log.Warning($"THORN: Failed to create event of type {type}({EventTypeName(type)}).  Secondary entity not found.");
            }

            ThnValue props = Field(table, 4);
            if (IsTable(props))
            {
                ThnValue value = Field(props, "duration");
                if (value.IsNil)
                {
                    scriptEvent.Flags |= ThornFlags.UseScriptDuration;
                }
                else
                {
                    scriptEvent.Duration = ToInt32(value.Number * 1000.0);
                }

                GetValue(ref scriptEvent.Flags, props, "flags");
                GetValue(ref scriptEvent.EventFlags, props, "event_flags");

                value = Field(props, "param_curve");
                if (IsTable(value))
                {
                    ReadParamCurve(scriptEvent, value);
                }

                GetValue(ref scriptEvent.PCurvePeriod, props, "pcurve_period");
            }

            if (type == (uint)ThornEventType.StartPathAnimation)
            {
                if (entity2 != null && entity2.EntityType is > ThornEntityType.Unknown and <= ThornEntityType.Hardpoint)
                {
                    type = (uint)ThornEventType.AttachEntity;
                }
            }
            else
            {
                if (type == OldEventStart)
                {
                    type = (uint)(entity1 != null && entity1.EntityType == ThornEntityType.Sound ? ThornEventType.StartSound :
                        ThornEventType.StartMotion);
                }

                if (type == (uint)ThornEventType.StartSound)
                {
                    if ((scriptEvent.Flags & ThornFlags.Sound3D) != 0 && entity1 != null)
                    {
                        ThornSoundEntity sound = new();
                        sound.CopyFrom(entity1);
                        if (entity1.EntityType == ThornEntityType.Sound && entity1 is ThornSoundEntity soundEntity)
                        {
                            sound.Props = soundEntity.Props;
                        }
                        sound.Flags |= ThornFlags.Sound3D;
                        player.SetEntityData(scriptEvent.EntityIndex1, sound);
                    }
                    scriptEvent.Flags &= ~(ThornFlags.Sound3D | ThornFlags.StreamSound);
                }
            }

            if (type == (uint)ThornEventType.StartIK && scriptEvent.EventTime == 0)
            {
                scriptEvent.EventTime = 1;
            }

            if (ScriptEvent.Create((ThornEventType)type, scriptEvent) is ScriptEvent created &&
                ReadEventProperties((ThornEventType)type, created.Data, props, entity1))
            {
                player.AddEvent(created.Data, out _);
            }
        }

        private void ReadUserProperty(ThnValue name, ThnValue value)
        {
            if (currentEntity != ThornEntity.InvalidIndex && !value.IsNil && !name.IsNil && IsString(value))
            {
                player.SetEntityUserString(currentEntity, ToText(name), ToText(value));
            }
        }

        private void AddEntity(ThornEntity entity, ThornEntity common, ThnValue table)
        {
            entity.CopyFrom(common);

            ThnValue value = Field(table, "spatialprops");
            if (!value.IsNil)
            {
                ThnValue position = Field(value, "pos");
                if (!position.IsNil)
                {
                    entity.Position = GetVector(position);
                }
                ThnValue orientation = Field(value, "orient");
                if (!orientation.IsNil)
                {
                    GetOrientation(ref entity.Orientation, orientation);
                }
            }

            player.AddEntity(entity, out currentEntity);

            if (entity.Label != null)
            {
                EntityIndex[entity.Label] = currentEntity;
            }

            value = Field(table, "userprops");
            ForEach(value, ReadUserProperty);

            currentEntity = ThornEntity.InvalidIndex;
        }

        private static void ReadPathProperties(ThnValue props, ref MotionPathProps pathProps)
        {
            ThnValue type = Field(props, "path_type");
            if (!type.IsNil)
            {
                pathProps.PathType = ToText(type);
                SplinePath? path = ThornPathTypes.Create(pathProps.PathType);
                pathProps.Path = path;
                if (path != null && GetString(props, "path_data") is string data)
                {
                    path.FromString(data);
                }
            }
            else
            {
                pathProps.PathType = ThornPathTypes.SplinePathName;
                SplinePath? path = ThornPathTypes.Create(ThornPathTypes.SplinePathName);
                if (path != null)
                {
                    pathProps.Path = path;
                    ThnValue points = Field(props, "control_pts");
                    if (!points.IsNil)
                    {
                        List<Vector> controlPoints = [];
                        for (uint i = 1; !Field(points, i).IsNil; i++)
                        {
                            controlPoints.Add(GetVector(Field(points, i)));
                        }
                        path.SetControlPoints(controlPoints);
                    }
                }
            }
        }

        private bool ReadEventProperties(ThornEventType type, ThornEvent data, ThnValue props, ThornEntity? entity1)
        {
            bool hasProps = IsTable(props);
            switch (type)
            {
                case ThornEventType.StartIK:
                    if (hasProps)
                    {
                        ReadIKProperties((ThornIKEvent)data, props);
                    }
                    break;

                case ThornEventType.StartMotion:
                    if (hasProps)
                    {
                        ThornMotionEvent motion = (ThornMotionEvent)data;

                        ThnValue value = Field(props, "animation");
                        motion.ScriptName = IsString(value) ? ToText(value) : null;

                        value = Field(props, "locked_bone");
                        motion.LockedBone = IsString(value) ? ToText(value) : null;

                        GetValue(ref motion.StartTime, props, "start_time");
                        GetValue(ref motion.TransitionDuration, props, "trans_time");
                        GetValue(ref motion.TimeScale, props, "time_scale");
                        GetValue(ref motion.Weight, props, "weight");

                        value = Field(props, "loop");
                        if (!value.IsNil && value.Number > 0)
                        {
                            motion.Flags |= ThornFlags.LoopMotion;
                        }

                        if (entity1 != null && entity1.EntityType == ThornEntityType.Compound)
                        {
                            GetValue(ref motion.TranslationScale, props, "trans_scale");
                        }
                        else
                        {
                            GetValue(ref motion.Heading, props, "heading");
                        }
                    }
                    break;

                case ThornEventType.StartSound:
                {
                    ThornSoundEvent sound = (ThornSoundEvent)data;
                    sound.StartTime = 0;
                    GetValue(ref sound.StartTime, props, "start_time");
                    break;
                }

                case ThornEventType.UserEvent:
                {
                    ThornUserEvent user = (ThornUserEvent)data;
                    user.Unknown2C = 0;

                    ThnValue value = Field(props, "user_event_string");
                    if (!value.IsNil && strings != null)
                    {
                        player.AddEvent(user, out int id);
                        user.EventId = id;
                        strings.SetUserEventString(user, ToText(value));
                    }
                    return false;
                }

                case ThornEventType.Subtitle:
                {
                    ThornSubtitleEvent subtitle = (ThornSubtitleEvent)data;
                    subtitle.StringId = 0;
                    GetValue(ref subtitle.StringId, props, "strid");
                    break;
                }

                case ThornEventType.StartPathAnimation:
                    if (hasProps)
                    {
                        ThornPathAnimEvent path = (ThornPathAnimEvent)data;
                        GetValue(ref path.StartPercent, props, "start_percent");
                        GetValue(ref path.StartPercent, props, "percent1");
                        GetValue(ref path.StopPercent, props, "stop_percent");
                        GetValue(ref path.StopPercent, props, "percent2");
                        path.Up = GetAxis(props, "up", (uint)path.Up);
                        path.Front = GetAxis(props, "front", (uint)path.Front);

                        ThnValue value = Field(props, "offset");
                        if (!value.IsNil)
                        {
                            path.Offset = GetVector(value);
                        }
                    }
                    break;

                case ThornEventType.AttachEntity:
                    if (hasProps)
                    {
                        ThornAttachEntityEvent attach = (ThornAttachEntityEvent)data;

                        ThnValue value = Field(props, "offset");
                        if (!value.IsNil)
                        {
                            attach.Offset = GetVector(value);
                        }
                        value = Field(props, "target_part");
                        if (!value.IsNil)
                        {
                            attach.TargetPart = ToText(value);
                        }
                        GetValue(ref attach.TargetType, props, "target_type");
                        attach.Up = GetAxis(props, "up", (uint)attach.Up);
                        attach.Front = GetAxis(props, "front", (uint)attach.Front);
                    }
                    break;

                case ThornEventType.ConnectHardpoints:
                    if (hasProps)
                    {
                        ThornConnectHardpointsEvent connect = (ThornConnectHardpointsEvent)data;

                        ThnValue value = Field(props, "hardpoint");
                        if (!value.IsNil)
                        {
                            connect.Hardpoint = ToText(value);
                        }
                        value = Field(props, "parent_hardpoint");
                        if (!value.IsNil)
                        {
                            connect.ParentHardpoint = ToText(value);
                        }
                    }
                    break;

                case ThornEventType.StartLightPropertyAnimation:
                {
                    ThornLightPropertyAnimEvent light = (ThornLightPropertyAnimEvent)data;
                    ThnValue value = Field(props, "lightprops");
                    if (IsTable(value))
                    {
                        light.PropertyMask = ReadLightProperties(value, ref light.TargetProps);
                        ConvertLightProperties(light);
                    }
                    break;
                }

                case ThornEventType.StartCameraPropertyAnimation:
                {
                    ThornCameraPropertyAnimEvent camera = (ThornCameraPropertyAnimEvent)data;
                    ThnValue cameraProps = Field(props, "cameraprops");
                    if (IsTable(cameraProps))
                    {
                        if (GetValue(ref camera.TargetProps.HFov, cameraProps, CameraPropertyNames[(int)CameraPropertyIndex.HFov]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.HFov);
                        }
                        if (GetValue(ref camera.TargetProps.NearPlane, cameraProps, CameraPropertyNames[(int)CameraPropertyIndex.Near]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.Near);
                        }
                        if (GetValue(ref camera.TargetProps.FarPlane, cameraProps, CameraPropertyNames[(int)CameraPropertyIndex.Far]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.Far);
                        }
                        if (GetValue(ref camera.TargetProps.HvAspect, cameraProps, CameraPropertyNames[(int)CameraPropertyIndex.Aspect]))
                        {
                            camera.PropertyMask |= Bit(CameraPropertyIndex.Aspect);
                        }
                    }
                    break;
                }

                case ThornEventType.StartSpatialPropertyAnimation:
                {
                    ThornSpatialPropertyAnimEvent spatial = (ThornSpatialPropertyAnimEvent)data;
                    ThnValue spatialProps = Field(props, "spatialprops");
                    if (!spatialProps.IsNil)
                    {
                        ThnValue value = Field(spatialProps, "axisrot");
                        if (IsTable(value))
                        {
                            spatial.PropertyMask |= Bit(SpatialPropertyIndex.AxisRotation);
                            spatial.AxisRotationAngle = (float)Field(value, 1).Number;
                            spatial.AxisRotationAxis = (Axis)ToInt32(Field(value, 2).Number);
                        }

                        value = Field(spatialProps, "pos");
                        if (!value.IsNil)
                        {
                            spatial.PropertyMask |= Bit(SpatialPropertyIndex.Position);
                            spatial.TargetProps.Transform.Translation = GetVector(value);
                        }

                        value = Field(spatialProps, "q_orient");
                        if (!value.IsNil)
                        {
                            spatial.PropertyMask |= Bit(SpatialPropertyIndex.Orientation);
                            spatial.TargetProps.Orientation = GetQuaternion(value);
                            spatial.Flags |= ThornFlags.QuaternionOrientation;
                        }
                        else
                        {
                            value = Field(spatialProps, "orient");
                            if (!value.IsNil)
                            {
                                spatial.PropertyMask |= Bit(SpatialPropertyIndex.Orientation);
                                GetOrientation(ref spatial.TargetProps.Transform.Orientation, value);
                            }
                        }
                    }

                    if (GetString(props, "target_part") is string targetPart)
                    {
                        spatial.TargetPart = targetPart;
                    }
                    GetValue(ref spatial.TargetType, props, "target_type");
                    break;
                }

                case ThornEventType.StartSubScene:
                {
                    ThornSubSceneEvent subScene = (ThornSubSceneEvent)data;
                    subScene.StartTime = 0;
                    GetValue(ref subScene.StartTime, props, "start_time");
                    break;
                }

                case ThornEventType.StartPSysPropertyAnimation:
                {
                    ThornPSysPropertyAnimEvent psys = (ThornPSysPropertyAnimEvent)data;
                    if (GetValue(ref psys.SParam, Field(props, "psysprops"), "sparam"))
                    {
                        psys.PropertyMask |= 1;
                    }
                    break;
                }

                case ThornEventType.StartAudioPropertyAnimation:
                {
                    ThornAudioPropertyAnimEvent audio = (ThornAudioPropertyAnimEvent)data;
                    audio.PropertyMask |= ReadAudioProperties(Field(props, "audioprops"), ref audio.TargetProps);
                    break;
                }

                case ThornEventType.StartFogPropertyAnimation:
                {
                    ThornFogPropertyAnimEvent fog = (ThornFogPropertyAnimEvent)data;
                    ThnValue value = Field(props, "fogprops");
                    if (IsTable(value))
                    {
                        fog.PropertyMask = ReadFogProperties(value, ref fog.TargetProps);
                    }
                    break;
                }

                case ThornEventType.StartReverbPropertyAnimation:
                {
                    ThornReverbPropertyAnimEvent reverb = (ThornReverbPropertyAnimEvent)data;
                    ThnValue value = Field(props, "reverbprops");
                    if (IsTable(value))
                    {
                        reverb.PropertyMask = ReadReverbProperties(value, ref reverb.TargetProps);
                    }
                    break;
                }

                case ThornEventType.StartFloorHeightAnimation:
                {
                    ThornFloorHeightAnimEvent floorHeight = (ThornFloorHeightAnimEvent)data;
                    GetValue(ref floorHeight.FloorHeight, props, "floor_height");
                    if (GetString(props, "target_part") is string targetPart)
                    {
                        floorHeight.TargetPart = targetPart;
                    }
                    GetValue(ref floorHeight.TargetType, props, "target_type");
                    break;
                }

            }
            return true;
        }
    }
}
