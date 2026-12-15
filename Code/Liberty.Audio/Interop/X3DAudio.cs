using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

internal static unsafe partial class X3DAudio
{
    private const string Dll = "xaudio2_9.dll";

    public const int HandleSize = 20;

    public const uint CalculateMatrix = 0x00000001;
    public const uint CalculateReverb = 0x00000010;
    public const uint CalculateDoppler = 0x00000020;

    public const uint SpeakerFrontLeft = 0x1;

    public const uint SpeakerFrontRight = 0x2;

    public const uint SpeakerFrontCenter = 0x4;

    private const int FlatCurvePointCount = 2;

    private static readonly DistanceCurvePoint* s_flatCurvePoints = MakeFlatCurvePoints();
    private static readonly DistanceCurve* s_flatCurve = MakeFlatCurve();

    private static readonly float* s_stereoChannelAzimuths = (float*)NativeMemory.AllocZeroed(SourcePcm.MaxChannels * sizeof(float));

    public static int Initialize(uint speakerChannelMask, float speedOfSound, Span<byte> instance)
    {
        if (instance.Length < HandleSize)
        {
            throw new ArgumentException("X3DAUDIO_HANDLE_BYTESIZE bytes", nameof(instance));
        }
        fixed (byte* handle = instance)
        {
            return X3DAudioInitialize(speakerChannelMask, speedOfSound, handle);
        }
    }

    public static void Calculate(ReadOnlySpan<byte> instance, in Listener listener, in EmitterSettings emitter, uint flags,
        Span<float> matrix, uint destinationChannels, out float dopplerFactor, out float reverbLevel)
    {
        if (instance.Length < HandleSize || emitter.ChannelCount is < 1 or > SourcePcm.MaxChannels || matrix.Length < emitter.ChannelCount * destinationChannels)
        {
            throw new ArgumentException("an instance, 1 or 2 channels and a matrix for them");
        }
        Emitter native = new()
        {
            ChannelCount = emitter.ChannelCount,
            ChannelAzimuths = emitter.ChannelCount > 1 ? s_stereoChannelAzimuths : null,
            OrientFront = emitter.OrientFront,
            OrientTop = emitter.OrientTop,
            Position = emitter.Position,
            Velocity = emitter.Velocity,
            VolumeCurve = s_flatCurve,
            CurveDistanceScaler = emitter.CurveDistanceScaler,
            DopplerScaler = emitter.DopplerScaler,
        };
        fixed (byte* handle = instance)
        fixed (Listener* listenerPointer = &listener)
        fixed (float* coefficients = matrix)
        {
            DspSettings dsp = new()
            {
                MatrixCoefficients = coefficients,
                SourceChannelCount = emitter.ChannelCount,
                DestinationChannelCount = destinationChannels,
            };
            X3DAudioCalculate(handle, listenerPointer, &native, flags, &dsp);
            dopplerFactor = dsp.DopplerFactor;
            reverbLevel = dsp.ReverbLevel;
        }
    }

    [LibraryImport(Dll)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int X3DAudioInitialize(uint speakerChannelMask, float speedOfSound, byte* instance);

    [LibraryImport(Dll)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void X3DAudioCalculate(byte* instance, Listener* listener, Emitter* emitter, uint flags, DspSettings* settings);

    private static DistanceCurvePoint* MakeFlatCurvePoints()
    {
        DistanceCurvePoint* points = (DistanceCurvePoint*)NativeMemory.Alloc(FlatCurvePointCount, (nuint)sizeof(DistanceCurvePoint));
        points[0] = new DistanceCurvePoint { Distance = 0.0f, DspSetting = 1.0f };
        points[1] = new DistanceCurvePoint { Distance = 1.0f, DspSetting = 1.0f };
        return points;
    }

    private static DistanceCurve* MakeFlatCurve()
    {
        DistanceCurve* curve = (DistanceCurve*)NativeMemory.Alloc((nuint)sizeof(DistanceCurve));
        *curve = new DistanceCurve { Points = s_flatCurvePoints, PointCount = FlatCurvePointCount };
        return curve;
    }

    public struct EmitterSettings
    {
        public uint ChannelCount;
        public Vector3 OrientFront;
        public Vector3 OrientTop;
        public Vector3 Position;
        public Vector3 Velocity;
        public float CurveDistanceScaler;
        public float DopplerScaler;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct DistanceCurvePoint
    {
        public float Distance;
        public float DspSetting;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct DistanceCurve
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
        public nint Cone;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Emitter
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
    private struct DspSettings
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
