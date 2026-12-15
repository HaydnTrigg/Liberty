using System;
using Liberty.Audio.Interop;
using Liberty.Platform;

namespace Liberty.Audio;

internal static class Reverb
{
    public const float MinDecayTime = 0.1f;

    private const float MaxDecayTime = 20.0f;

    private const float MinDamping = 0.1f;

    public const float MaxDamping = 2.0f;

    private readonly record struct I3dl2Parameters(float WetDryMix, int Room, int RoomHighFrequency, float RoomRolloffFactor,
        float DecayTime, float DecayHighFrequencyRatio, int Reflections, float ReflectionsDelay, int Reverb,
        float ReverbDelay, float Diffusion, float Density, float HighFrequencyReference);

    private static readonly I3dl2Parameters s_generic = new(100, -1000, -100, 0.0f, 1.49f, 0.83f, -2602, 0.007f, 200, 0.011f, 100.0f, 100.0f, 5000.0f);

    private static readonly I3dl2Parameters s_paddedCell = new(100, -1000, -6000, 0.0f, 0.17f, 0.10f, -1204, 0.001f, 207, 0.002f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_room = new(100, -1000, -454, 0.0f, 0.40f, 0.83f, -1646, 0.002f, 53, 0.003f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_bathroom = new(100, -1000, -1200, 0.0f, 1.49f, 0.54f, -370, 0.007f, 1030, 0.011f, 100.0f, 60.0f, 5000.0f);
    private static readonly I3dl2Parameters s_livingRoom = new(100, -1000, -6000, 0.0f, 0.50f, 0.10f, -1376, 0.003f, -1104, 0.004f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_stoneRoom = new(100, -1000, -300, 0.0f, 2.31f, 0.64f, -711, 0.012f, 83, 0.017f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_auditorium = new(100, -1000, -476, 0.0f, 4.32f, 0.59f, -789, 0.020f, -289, 0.030f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_concertHall = new(100, -1000, -500, 0.0f, 3.92f, 0.70f, -1230, 0.020f, -2, 0.029f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_cave = new(100, -1000, 0, 0.0f, 2.91f, 1.30f, -602, 0.015f, -302, 0.022f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_arena = new(100, -1000, -698, 0.0f, 7.24f, 0.33f, -1166, 0.020f, 16, 0.030f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_hangar = new(100, -1000, -1000, 0.0f, 10.05f, 0.23f, -602, 0.020f, 198, 0.030f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_carpetedHallway = new(100, -1000, -4000, 0.0f, 0.30f, 0.10f, -1831, 0.002f, -1630, 0.030f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_hallway = new(100, -1000, -300, 0.0f, 1.49f, 0.59f, -1219, 0.007f, 441, 0.011f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_stoneCorridor = new(100, -1000, -237, 0.0f, 2.70f, 0.79f, -1214, 0.013f, 395, 0.020f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_alley = new(100, -1000, -270, 0.0f, 1.49f, 0.86f, -1204, 0.007f, -4, 0.011f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_forest = new(100, -1000, -3300, 0.0f, 1.49f, 0.54f, -2560, 0.162f, -613, 0.088f, 79.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_city = new(100, -1000, -800, 0.0f, 1.49f, 0.67f, -2273, 0.007f, -2217, 0.011f, 50.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_mountains = new(100, -1000, -2500, 0.0f, 1.49f, 0.21f, -2780, 0.300f, -2014, 0.100f, 27.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_quarry = new(100, -1000, -1000, 0.0f, 1.49f, 0.83f, -10000, 0.061f, 500, 0.025f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_plain = new(100, -1000, -2000, 0.0f, 1.49f, 0.50f, -2466, 0.179f, -2514, 0.100f, 21.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_parkingLot = new(100, -1000, 0, 0.0f, 1.65f, 1.50f, -1363, 0.008f, -1153, 0.012f, 100.0f, 100.0f, 5000.0f);
    private static readonly I3dl2Parameters s_sewerPipe = new(100, -1000, -1000, 0.0f, 2.81f, 0.14f, 429, 0.014f, 648, 0.021f, 80.0f, 60.0f, 5000.0f);
    private static readonly I3dl2Parameters s_underwater = new(100, -1000, -4000, 0.0f, 1.49f, 0.10f, -449, 0.007f, 1700, 0.011f, 100.0f, 100.0f, 5000.0f);

    private static readonly I3dl2Parameters[] s_environmentPresets =
    [
        s_generic,
        s_paddedCell,
        s_room,
        s_bathroom,
        s_livingRoom,
        s_stoneRoom,
        s_auditorium,
        s_concertHall,
        s_cave,
        s_arena,
        s_hangar,
        s_carpetedHallway,
        s_hallway,
        s_stoneCorridor,
        s_alley,
        s_forest,
        s_city,
        s_mountains,
        s_quarry,
        s_plain,
        s_parkingLot,
        s_sewerPipe,
        s_underwater,
        s_generic,
        s_generic,
        s_generic,
    ];

    public static ReverbParameters Parameters(EaxEnvironment environment, float decayTime, float damping)
    {
        I3dl2Parameters preset = s_environmentPresets[Enum.IsDefined(environment) ? (int)environment : (int)EaxEnvironment.Generic] with
        {
            DecayTime = Math.Clamp(decayTime, MinDecayTime, MaxDecayTime),
            DecayHighFrequencyRatio = Math.Clamp(damping, MinDamping, MaxDamping),
        };
        ReverbParameters native = Convert(preset);
        native.WetDryMix = 100.0f;
        return native;
    }

    private static ReverbParameters Convert(in I3dl2Parameters preset)
    {
        const int MaxReflectionsDelay = 300;
        const int MaxReverbDelay = 85;
        const int FlatEqGain = 8;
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
            RoomFilterMain = preset.Room / Positional.CentibelsPerDecibel,
            RoomFilterHighFrequency = preset.RoomHighFrequency / Positional.CentibelsPerDecibel,
        };

        if (preset.DecayHighFrequencyRatio >= 1.0f)
        {
            int index = Math.Max((int)(-4.0 * Math.Log10(preset.DecayHighFrequencyRatio)), -FlatEqGain);
            native.LowEqGain = (byte)(index < 0 ? index + FlatEqGain : FlatEqGain);
            native.HighEqGain = FlatEqGain;
            native.DecayTime = preset.DecayTime * preset.DecayHighFrequencyRatio;
        }
        else
        {
            int index = Math.Max((int)(4.0 * Math.Log10(preset.DecayHighFrequencyRatio)), -FlatEqGain);
            native.LowEqGain = FlatEqGain;
            native.HighEqGain = (byte)(index < 0 ? index + FlatEqGain : FlatEqGain);
            native.DecayTime = preset.DecayTime;
        }

        float reflectionsDelay = preset.ReflectionsDelay * 1000.0f;
        if (reflectionsDelay >= MaxReflectionsDelay)
        {
            reflectionsDelay = MaxReflectionsDelay - 1;
        }
        else if (reflectionsDelay <= 1)
        {
            reflectionsDelay = 1;
        }
        native.ReflectionsDelay = (uint)reflectionsDelay;

        float reverbDelay = preset.ReverbDelay * 1000.0f;
        if (reverbDelay >= MaxReverbDelay)
        {
            reverbDelay = MaxReverbDelay - 1;
        }
        native.ReverbDelay = (byte)reverbDelay;

        native.ReflectionsGain = preset.Reflections / 100.0f;
        native.ReverbGain = preset.Reverb / 100.0f;
        native.EarlyDiffusion = (byte)(15.0f * preset.Diffusion / 100.0f);
        native.LateDiffusion = native.EarlyDiffusion;
        native.Density = preset.Density;
        native.RoomFilterFrequency = preset.HighFrequencyReference;
        native.WetDryMix = preset.WetDryMix;
        native.DisableLateField = 0;
        return native;
    }
}
