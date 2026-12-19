using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Thorn;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Client.Test;

public static class ThornRecorder
{
    public static ThornControl Create(string entity, List<string> calls) => new Recorder(entity, calls);

    internal static string Format(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        return string.Create(CultureInfo.InvariantCulture, $"{bits:X8}({value})");
    }

    internal static string Format(bool value) => value ? "1" : "0";

    internal static string Format(string? text) => text == null ? "null" : "\"" + text + "\"";

    internal static string Format(in Vector value) => "(" + Format(value.X) + " " + Format(value.Y) + " " + Format(value.Z) + ")";

    internal static string Format(in Matrix3 value)
    {
        string text = "(";
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                text += Format(value[row, column]);
                text += (row == 2 && column == 2) ? ")" : " ";
            }
        }
        return text;
    }

    internal static string Format(in Transform value) => "(" + Format(value.Orientation) + " " + Format(value.Translation) + ")";

    internal static string Format(LightRgb color) => $"({color.R} {color.G} {color.B})";

    internal static string Format(D3DColorValue color) =>
        "(" + Format(color.R) + " " + Format(color.G) + " " + Format(color.B) + " " + Format(color.A) + ")";

    internal static string Format(D3DLight light) =>
        $"({(int)light.Type} " + Format(light.Diffuse) + " " + Format(light.Specular) + " " + Format(light.Ambient) + " " +
            Format(light.Position) + " " + Format(light.Direction) + " " + Format(light.Range) + " " + Format(light.Falloff) + " " +
            Format(light.ConstantAttenuation) + " " + Format(light.LinearAttenuation) + " " + Format(light.QuadraticAttenuation) + " " + Format(light.Theta) + " " +
            Format(light.Phi) + ")";

    internal static string Format(ThornAudioProperties audio) =>
        "(" + Format(audio.Attenuation) + " " + Format(audio.Pan) + " " + Format(audio.MinimumDistance) + " " + Format(audio.MaximumDistance) +
            $" {audio.InsideConeAngle} {audio.OutsideConeAngle} " + Format(audio.OutsideConeAttenuation) + " " + Format(audio.ReverbMix) + ")";

    internal static string Format(ThornFogProperties fog) =>
        "(" + Format(fog.FogOn) + " " + Format(fog.FogTable) + " " + Format(fog.FogColor) + $" {(uint)fog.FogMode} " +
            Format(fog.FogStart) + " " + Format(fog.FogEnd) + " " + Format(fog.FogDensity) + ")";

    internal static List<ThornEvent> Events = [];

    internal static string FormatEvent(ThornEvent @event)
    {
        uint flags = (@event.UseScriptDuration ? 0x01u : 0u) | @event switch
        {
            ThornMotionEvent { Loop: true } => 0x02u,
            ThornSoundEvent { Loop: true } => 0x08u,
            _ => 0u,
        };
        return $"[{(int)@event.EventType} {@event.EventTime} {flags:X8} {@event.EventFlags:X8} {Events.IndexOf(@event)} {@event.Duration} {@event.EntityIndex} {@event.TargetEntityIndex}";
    }

    internal static string Format(ThornMotionEvent motion) =>
        FormatEvent(motion) + " " + Format(motion.StartTime) + " " + Format(motion.TransitionDuration) + " " + Format(motion.TimeScale) + " " +
            Format(motion.Weight) + " " + Format(motion.ScriptName) + " " + Format(motion.Heading) + " " +
            Format(motion.LockedBone) + " " + Format(motion.TranslationScale) + "]";

    internal static string Format(ThornConnectHardpointsEvent connect) =>
        FormatEvent(connect) + " " + Format(connect.Hardpoint) + " " + Format(connect.ParentHardpoint) + "]";

    internal static string Format(ThornIKEvent inverseKinematicsEvent) =>
        FormatEvent(inverseKinematicsEvent) + $" {Events.IndexOf(inverseKinematicsEvent)} {inverseKinematicsEvent.CountToRoot} {(int)inverseKinematicsEvent.UpAxis} {(int)inverseKinematicsEvent.FrontAxis} " +
            Format(inverseKinematicsEvent.DampingFactor) + " " + Format(inverseKinematicsEvent.PointAt) + " " + Format(inverseKinematicsEvent.MoveTo) + " " + Format(inverseKinematicsEvent.TransitionDuration) + " " +
            Format(inverseKinematicsEvent.EndEffector) + " " + Format(inverseKinematicsEvent.TargetPart) + $" {(uint)inverseKinematicsEvent.TargetType} " + Format(inverseKinematicsEvent.EndEffectorTransform) + "]";

    internal static string Format(ThornSoundEvent sound) => FormatEvent(sound) + $" {sound.StartTime}]";

    public class Recorder : ThornControl
    {
        public Recorder(string entity, List<string> calls)
        {
            Entity = entity;
            Calls = calls;
            Orientation = Matrix3.Identity;
            Light = default;
            Audio = default;
            ReverbEnvironment = EaxEnvironment.Generic;
            ReverbVolume = 0;
            ReverbDecay = 0;
            ReverbDamping = 0;
            Position = default;
            Direction = default;
        }

        public GeneralResult Record(string method, string arguments)
        {
            string line = method;
            line += ' ';
            line += Entity;
            if (arguments.Length != 0)
            {
                line += ' ';
                line += arguments;
            }
            Calls.Add(line);
            return GeneralResult.Ok;
        }

        public override void SetPosition(Vector position)
        {
            this.Position = position;
            Record("IGeoTransformControl.SetPosition", Format(this.Position));
        }

        public override void SetOrientation(Matrix3 orientation)
        {
            this.Orientation = orientation;
            Record("IGeoTransformControl.SetOrientation", Format(this.Orientation));
        }

        public override Vector GetPosition(Vector position)
        {
            position = this.Position;
            Record("IGeoTransformControl.GetPosition", Format(position));
            return position;
        }

        public override Matrix3 GetOrientation(Matrix3 orientation)
        {
            orientation = this.Orientation;
            Record("IGeoTransformControl.GetOrientation", Format(orientation));
            return orientation;
        }

        public override bool StartMotion(ThornMotionEvent motion) => Record("ICompoundControl.StartMotion", Format(motion)) == GeneralResult.Ok;

        public override void StopMotion(ThornMotionEvent motion) => Record("ICompoundControl.StopMotion", Format(motion));

        public override void SetFloorHeight(float height)
        {
            FloorHeight = height;
            Record("ICompoundControl.SetFloorHeight", Format(FloorHeight));
        }

        public override void Update(uint deltaTime) => Record("ICompoundControl.Update", $"{deltaTime}");

        public override bool ConnectHardpoints(ThornConnectHardpointsEvent connect) =>
            Record("ICompoundControl.ConnectHardpoints", Format(connect)) == GeneralResult.Ok;

        public override void DisconnectHardpoints(ThornConnectHardpointsEvent connect) =>
            Record("ICompoundControl.DisconnectHardpoints", Format(connect));

        public override Transform GetPartTransform(ThornTargetType targetType, string? targetPart, Transform partTransform)
        {
            partTransform = Transform.Identity;
            Record("ICompoundControl.GetPartTransform", $"{(uint)targetType} " + Format(targetPart) + " " + Format(partTransform));
            return partTransform;
        }

        public override float GetFloorHeight()
        {
            Record("ICompoundControl.GetFloorHeight", Format(FloorHeight));
            return FloorHeight;
        }

        public override bool StartIK(ThornIKEvent inverseKinematicsEvent, Vector position, Matrix3 orientation) =>
            Record("IIKControl.StartIK", Format(inverseKinematicsEvent) + " " + Format(position) + " " + Format(orientation)) == GeneralResult.Ok;

        public override void StopIK(ThornIKEvent inverseKinematicsEvent) => Record("IIKControl.StopIK", Format(inverseKinematicsEvent));

        public override void UpdateIK(ThornIKEvent inverseKinematicsEvent, Vector position, Matrix3 orientation) =>
            Record("IIKControl.UpdateIK", Format(inverseKinematicsEvent) + " " + Format(position) + " " + Format(orientation));

        public override void SetHorizontalFov(float fov)
        {
            Camera.HorizontalFov = fov;
            Record("ICameraControl.SetHorizontalFov", Format(fov));
        }

        public override void SetVToHAspectRatio() => Record("ICameraControl.SetVToHAspectRatio", "");

        public override void SetNearPlaneDistance(float distance)
        {
            Camera.NearPlane = distance;
            Record("ICameraControl.SetNearPlaneDistance", Format(distance));
        }

        public override void SetFarPlaneDistance(float distance)
        {
            Camera.FarPlane = distance;
            Record("ICameraControl.SetFarPlaneDistance", Format(distance));
        }

        public override float GetHorizontalFov(float fov)
        {
            fov = Camera.HorizontalFov;
            Record("ICameraControl.GetHorizontalFov", Format(fov));
            return fov;
        }

        public override float GetVToHAspectRatio(float aspectRatio)
        {
            aspectRatio = Camera.AspectRatio;
            Record("ICameraControl.GetVToHAspectRatio", Format(aspectRatio));
            return aspectRatio;
        }

        public override float GetNearPlaneDistance(float distance)
        {
            distance = Camera.NearPlane;
            Record("ICameraControl.GetNearPlaneDistance", Format(distance));
            return distance;
        }

        public override float GetFarPlaneDistance(float distance)
        {
            distance = Camera.FarPlane;
            Record("ICameraControl.GetFarPlaneDistance", Format(distance));
            return distance;
        }

        public override void SetOn(bool isOn)
        {
            this.IsOn = isOn;
            Record("ID3DLightControl.SetOn", Format(isOn));
        }

        public override void SetLight(D3DLight light)
        {
            this.Light = light;
            Record("ID3DLightControl.SetLight", Format(light));
        }

        public override void SetDirection(Vector direction)
        {
            this.Direction = direction;
            Record("ID3DLightControl.SetDirection", Format(direction));
        }

        public override bool GetOn(bool isOn)
        {
            isOn = this.IsOn;
            Record("ID3DLightControl.GetOn", Format(isOn));
            return isOn;
        }

        public override D3DLight GetLight(D3DLight light)
        {
            light = this.Light;
            Record("ID3DLightControl.GetLight", Format(light));
            return light;
        }

        public override Vector GetDirection(Vector direction)
        {
            direction = this.Direction;
            Record("ID3DLightControl.GetDirection", Format(direction));
            return direction;
        }

        public override bool StartSound(ThornSoundEvent sound, uint time) =>
            Record("ISoundControl.StartSound", Format(sound) + $" {time}") == GeneralResult.Ok;

        public override void StopSound() => Record("ISoundControl.StopSound", "");

        public override void SetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
        {
            Audio = properties;
            Record("ISoundControl.SetProperties", Format(Audio) + $" {propertyMask}");
        }

        public override ThornAudioProperties GetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
        {
            properties = Audio;
            Record("ISoundControl.GetProperties", Format(properties) + $" {propertyMask}");
            return properties;
        }

        public override void SetReverb(EaxEnvironment environment, float volume, float decay, float damping)
        {
            ReverbEnvironment = environment;
            ReverbVolume = volume;
            this.ReverbDecay = decay;
            this.ReverbDamping = damping;
            Record("IReverbControl.SetReverb", $"{(uint)environment} " + Format(volume) + " " + Format(decay) + " " + Format(damping));
        }

        public override ThornReverbProperties GetReverb(ThornReverbProperties reverb)
        {
            Record("IReverbControl.GetReverb", $"{(uint)ReverbEnvironment} " + Format(ReverbVolume) + " " + Format(ReverbDecay) + " " + Format(ReverbDamping));
            return new() { Environment = ReverbEnvironment, Volume = ReverbVolume, Decay = ReverbDecay, Damping = ReverbDamping };
        }

        public override void SetFogOn(bool isOn)
        {
            Fog.FogOn = isOn;
            Record("IFogControl.SetFogOn", Format(isOn));
        }

        public override void SetFogColor(LightRgb color)
        {
            Fog.FogColor = color;
            Record("IFogControl.SetFogColor", Format(color));
        }

        public override void SetFogRange(float start, float end, float density)
        {
            Fog.FogStart = start;
            Fog.FogEnd = end;
            Fog.FogDensity = density;
            Record("IFogControl.SetFogRange", Format(start) + " " + Format(end) + " " + Format(density));
        }

        public override void SetFogMode(bool table, FogMode mode)
        {
            Fog.FogTable = table;
            Fog.FogMode = mode;
            Record("IFogControl.SetFogMode", Format(table) + $" {(uint)mode}");
        }

        public override ThornFogProperties GetFogProperties(ThornFogProperties properties)
        {
            properties = Fog;
            Record("IFogControl.GetFogProperties", Format(properties));
            return properties;
        }

        public override bool StartParticleSystem() => Record("IPSysControl.StartParticleSystem", "") == GeneralResult.Ok;

        public override void StopParticleSystem() => Record("IPSysControl.StopParticleSystem", "");

        public override void UpdateParticleSystem(uint deltaTime) => Record("IPSysControl.UpdateParticleSystem", $"{deltaTime}");

        public override void SetParticleSystemParameter(float parameter)
        {
            ParticleParameter = parameter;
            Record("IPSysControl.SetParticleSystemParameter", Format(ParticleParameter));
        }

        public override float GetParticleSystemParameter(float parameter)
        {
            parameter = ParticleParameter;
            Record("IPSysControl.GetParticleSystemParameter", Format(parameter));
            return parameter;
        }

        public string Entity = "";
        public List<string> Calls;
        public Vector Position;
        public Matrix3 Orientation;
        public float FloorHeight;
        public ThornCameraProperties Camera;
        public Vector Direction;
        public bool IsOn;
        public D3DLight Light;
        public ThornAudioProperties Audio;
        public EaxEnvironment ReverbEnvironment;
        public float ReverbVolume;
        public float ReverbDecay;
        public float ReverbDamping;
        public ThornFogProperties Fog;
        public float ParticleParameter;
    }
}
