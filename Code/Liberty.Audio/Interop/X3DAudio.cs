using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

internal static unsafe partial class X3DAudio
{
    private const string Dll = "xaudio2_9.dll";

    public const int HandleSize = 20;

    public const float Pi = 3.141592654f;

    public const uint CalculateMatrix = 0x00000001;
    public const uint CalculateReverb = 0x00000010;
    public const uint CalculateDoppler = 0x00000020;

    public const uint SpeakerFrontLeft = 0x1;
    public const uint SpeakerFrontRight = 0x2;
    public const uint SpeakerFrontCenter = 0x4;

    [LibraryImport(Dll)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int X3DAudioInitialize(uint speakerChannelMask, float speedOfSound, byte* instance);

    [LibraryImport(Dll)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial void X3DAudioCalculate(byte* instance, Listener* listener, Emitter* emitter, uint flags, DspSettings* settings);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct DistanceCurvePoint
    {
        public float Distance;
        public float DspSetting;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct DistanceCurve
    {
        public DistanceCurvePoint* Points;
        public uint PointCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct Listener
    {
        public Vector3 OrientFront;
        public Vector3 OrientTop;
        public Vector3 Position;
        public Vector3 Velocity;
        public void* Cone;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct Emitter
    {
        public void* Cone;
        public Vector3 OrientFront;
        public Vector3 OrientTop;
        public Vector3 Position;
        public Vector3 Velocity;
        public float InnerRadius;
        public float InnerRadiusAngle;
        public uint ChannelCount;
        public float ChannelRadius;
        public float* ChannelAzimuths;
        public DistanceCurve* VolumeCurve;
        public DistanceCurve* LfeCurve;
        public DistanceCurve* LpfDirectCurve;
        public DistanceCurve* LpfReverbCurve;
        public DistanceCurve* ReverbCurve;
        public float CurveDistanceScaler;
        public float DopplerScaler;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct DspSettings
    {
        public float* MatrixCoefficients;
        public float* DelayTimes;
        public uint SourceChannelCount;
        public uint DestinationChannelCount;
        public float LpfDirectCoefficient;
        public float LpfReverbCoefficient;
        public float ReverbLevel;
        public float DopplerFactor;
        public float EmitterToListenerAngle;
        public float EmitterToListenerDistance;
        public float EmitterVelocityComponent;
        public float ListenerVelocityComponent;
    }
}
