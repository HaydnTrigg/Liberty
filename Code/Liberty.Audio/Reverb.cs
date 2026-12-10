using System;
using Liberty.Audio.Interop;

namespace Liberty.Audio;

internal static class Reverb
{
    public const uint GenericEnvironment = 0;

    public const uint EnvironmentCount = 26;

    private readonly record struct I3dl2(float WetDryMix, int Room, int RoomHighFrequency, float RoomRolloffFactor,
        float DecayTime, float DecayHighFrequencyRatio, int Reflections, float ReflectionsDelay, int Reverb,
        float ReverbDelay, float Diffusion, float Density, float HighFrequencyReference);

    private static readonly I3dl2 Generic = new(100, -1000, -100, 0.0f, 1.49f, 0.83f, -2602, 0.007f, 200, 0.011f, 100.0f, 100.0f, 5000.0f);

    private static readonly I3dl2[] EnvironmentPresets =
    [
        Generic,
        new(100, -1000, -6000, 0.0f, 0.17f, 0.10f, -1204, 0.001f, 207, 0.002f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -454, 0.0f, 0.40f, 0.83f, -1646, 0.002f, 53, 0.003f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -1200, 0.0f, 1.49f, 0.54f, -370, 0.007f, 1030, 0.011f, 100.0f, 60.0f, 5000.0f),
        new(100, -1000, -6000, 0.0f, 0.50f, 0.10f, -1376, 0.003f, -1104, 0.004f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -300, 0.0f, 2.31f, 0.64f, -711, 0.012f, 83, 0.017f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -476, 0.0f, 4.32f, 0.59f, -789, 0.020f, -289, 0.030f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -500, 0.0f, 3.92f, 0.70f, -1230, 0.020f, -2, 0.029f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, 0, 0.0f, 2.91f, 1.30f, -602, 0.015f, -302, 0.022f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -698, 0.0f, 7.24f, 0.33f, -1166, 0.020f, 16, 0.030f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -1000, 0.0f, 10.05f, 0.23f, -602, 0.020f, 198, 0.030f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -4000, 0.0f, 0.30f, 0.10f, -1831, 0.002f, -1630, 0.030f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -300, 0.0f, 1.49f, 0.59f, -1219, 0.007f, 441, 0.011f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -237, 0.0f, 2.70f, 0.79f, -1214, 0.013f, 395, 0.020f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -270, 0.0f, 1.49f, 0.86f, -1204, 0.007f, -4, 0.011f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -3300, 0.0f, 1.49f, 0.54f, -2560, 0.162f, -613, 0.088f, 79.0f, 100.0f, 5000.0f),
        new(100, -1000, -800, 0.0f, 1.49f, 0.67f, -2273, 0.007f, -2217, 0.011f, 50.0f, 100.0f, 5000.0f),
        new(100, -1000, -2500, 0.0f, 1.49f, 0.21f, -2780, 0.300f, -2014, 0.100f, 27.0f, 100.0f, 5000.0f),
        new(100, -1000, -1000, 0.0f, 1.49f, 0.83f, -10000, 0.061f, 500, 0.025f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -2000, 0.0f, 1.49f, 0.50f, -2466, 0.179f, -2514, 0.100f, 21.0f, 100.0f, 5000.0f),
        new(100, -1000, 0, 0.0f, 1.65f, 1.50f, -1363, 0.008f, -1153, 0.012f, 100.0f, 100.0f, 5000.0f),
        new(100, -1000, -1000, 0.0f, 2.81f, 0.14f, 429, 0.014f, 648, 0.021f, 80.0f, 60.0f, 5000.0f),
        new(100, -1000, -4000, 0.0f, 1.49f, 0.10f, -449, 0.007f, 1700, 0.011f, 100.0f, 100.0f, 5000.0f),
        Generic,
        Generic,
        Generic,
    ];

    public static ReverbParameters Parameters(uint environment, float decayTime, float damping)
    {
        I3dl2 preset = EnvironmentPresets[environment < EnvironmentCount ? environment : GenericEnvironment] with
        {
            DecayTime = Math.Clamp(decayTime, 0.1f, 20.0f),
            DecayHighFrequencyRatio = Math.Clamp(damping, 0.1f, 2.0f),
        };
        ReverbParameters native = Convert(preset);
        native.WetDryMix = 100.0f;
        return native;
    }

    private static ReverbParameters Convert(in I3dl2 i3dl2)
    {
        const int maxReflectionsDelay = 300;
        const int maxReverbDelay = 85;
        ReverbParameters native = new()
        {
            RearDelay = 5,
            SideDelay = 5,
            PositionLeft = 6,
            PositionRight = 6,
            PositionMatrixLeft = 27,
            PositionMatrixRight = 27,
            RoomSize = 100.0f,
            LowEqCutoff = 4,
            HighEqCutoff = 6,
            RoomFilterMain = i3dl2.Room / 100.0f,
            RoomFilterHighFrequency = i3dl2.RoomHighFrequency / 100.0f,
        };

        if (i3dl2.DecayHighFrequencyRatio >= 1.0f)
        {
            int index = Math.Max((int)(-4.0 * Math.Log10(i3dl2.DecayHighFrequencyRatio)), -8);
            native.LowEqGain = (byte)(index < 0 ? index + 8 : 8);
            native.HighEqGain = 8;
            native.DecayTime = i3dl2.DecayTime * i3dl2.DecayHighFrequencyRatio;
        }
        else
        {
            int index = Math.Max((int)(4.0 * Math.Log10(i3dl2.DecayHighFrequencyRatio)), -8);
            native.LowEqGain = 8;
            native.HighEqGain = (byte)(index < 0 ? index + 8 : 8);
            native.DecayTime = i3dl2.DecayTime;
        }

        float reflectionsDelay = i3dl2.ReflectionsDelay * 1000.0f;
        if (reflectionsDelay >= maxReflectionsDelay)
        {
            reflectionsDelay = maxReflectionsDelay - 1;
        }
        else if (reflectionsDelay <= 1)
        {
            reflectionsDelay = 1;
        }
        native.ReflectionsDelay = (uint)reflectionsDelay;

        float reverbDelay = i3dl2.ReverbDelay * 1000.0f;
        if (reverbDelay >= maxReverbDelay)
        {
            reverbDelay = maxReverbDelay - 1;
        }
        native.ReverbDelay = (byte)reverbDelay;

        native.ReflectionsGain = i3dl2.Reflections / 100.0f;
        native.ReverbGain = i3dl2.Reverb / 100.0f;
        native.EarlyDiffusion = (byte)(15.0f * i3dl2.Diffusion / 100.0f);
        native.LateDiffusion = native.EarlyDiffusion;
        native.Density = i3dl2.Density;
        native.RoomFilterFrequency = i3dl2.HighFrequencyReference;
        native.WetDryMix = i3dl2.WetDryMix;
        native.DisableLateField = 0;
        return native;
    }
}
