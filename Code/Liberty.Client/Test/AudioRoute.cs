using System;
using System.Linq;
using Liberty.Audio;
using Liberty.Client.Audio;
using Liberty.Client.Common;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class AudioRoute
{
    public static readonly TestRoute Route = new() { Name = "audio", Start = Start, Update = Update };
    internal const ulong MusicTime = 10000;
    internal const ulong InstanceTime = 1000;
    internal const ulong EndSlack = 500;

    public enum Step
    {
        StepMusic,
        StepSoundPlaying,
        StepSoundEnding,
        StepStreamPlaying,
        StepStreamLooping,
        StepDone,
    }

    public class OneShot
    {
        public string? Nickname;
        public bool Is3D;
    }

    internal static readonly OneShot[] s_oneShots = new OneShot[]
    {
        new OneShot { Nickname = "ui_select_confirm", Is3D = false },
        new OneShot { Nickname = "shield_offline", Is3D = true },
        new OneShot { Nickname = null, Is3D = false },
    };
    internal static readonly string? s_streamedSound = "ui_effects_test";
    internal static Step s_step;
    internal static ulong s_stepStart;
    internal static int s_oneShot;
    internal static ArchetypeClient.SoundArchetype? s_sound;
    internal static Sound.Source? s_instance;
    internal static uint s_soundLength;
    internal static AudioStream? s_stream;
    internal static uint s_streamLength;

    internal static void Enter(Step next)
    {
        s_step = next;
        s_stepStart = (ulong)Environment.TickCount64;
    }

    internal static ulong Elapsed() => (ulong)Environment.TickCount64 - s_stepStart;

    internal static uint Length(ArchetypeClient.SoundArchetype archetype) =>
        archetype.GetLoaded() is { Destroyed: false } loaded ? loaded.DurationMilliseconds : 0;

    internal static void LetGo()
    {
        if (s_instance != null)
        {
            s_instance.Release();
            s_instance = null;
        }
        if (s_sound != null)
        {
            s_sound.Release();
            s_sound = null;
        }
    }

    internal static void PlayOneShot()
    {
        OneShot next = s_oneShots[s_oneShot];
        if (next.Nickname != null)
        {
            s_sound = ArchetypeClient.IniSound.Find(new IdString(next.Nickname));
        }
        else if (VoiceProfile.Find(NicknameId.Create("NNVoice")) is VoiceProfile voice && voice.Lines.Count != 0)
        {
            s_sound = voice.FindLine(voice.Lines.Keys.First());
        }
        string name = next.Nickname != null ? next.Nickname : "the NNVoice's first line";
        if (s_sound == null || !s_sound.AddRef() || s_sound.GetLoaded() == null)
        {
            s_sound = null;
            string why = $"{name} did not load";
            TestDriver.Finish(false, why);
            return;
        }
        s_soundLength = Length(s_sound);

        PlayOptions soundParameters = new PlayOptions();
        soundParameters.Is3d = next.Is3D;
        if (next.Is3D)
        {
            ClientSoundManager.Current.GetEarOrientation(out Matrix3 ear);
            soundParameters.Position = ClientSoundManager.Current.GetEarPosition() + ear.GetI() * 100.0f;
        }
        if (!Sound.Play(s_sound, soundParameters, ref s_instance, false) || s_instance == null)
        {
            string why = $"{name} did not play";
            TestDriver.Finish(false, why);
            return;
        }
        TestDriver.Report($"{name} playing ({s_soundLength} ms)");
        Enter(Step.StepSoundPlaying);
    }

    internal static void OpenStream()
    {
        ArchetypeClient.SoundArchetype? effect = ArchetypeClient.IniSound.Find(new IdString(s_streamedSound));
        if (effect == null || !effect.AddRef())
        {
            TestDriver.Finish(false, "the streamed sound did not load");
            return;
        }
        s_streamLength = Length(effect);
        s_stream = ClientStreamer.Open(effect.GetFile(), play: true, loop: true);
        effect.Release();
        if (s_stream == null)
        {
            TestDriver.Finish(false, "the stream did not open");
            return;
        }
        TestDriver.Report($"stream open ({s_streamLength} ms)");
        Enter(Step.StepStreamPlaying);
    }

    internal static void Start()
    {
        if (!ClientSoundManager.IsAvailable || !ClientStreamer.Started)
        {
            TestDriver.Finish(false, "no sound manager or streamer");
            return;
        }
        Enter(Step.StepMusic);
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepMusic:
            {
                Sound.Source? music = null;
                bool playing = false;
                if (Sound.GetMusic(ref music))
                {
                    AudioStream? musicStream = ((Sound.StreamedSource)music).Stream;
                    playing = musicStream != null && musicStream.Status == StreamStatus.Playing;
                    music.Release();
                }
                if (playing)
                {
                    TestDriver.Report("music playing");
                    PlayOneShot();
                }
                else if (Elapsed() > MusicTime)
                {
                    TestDriver.Finish(false, "the menu's music is not playing");
                }
                break;
            }

            case Step.StepSoundPlaying:
                if (ClientSoundManager.Current.GetPlayingSoundCount() > 0)
                {
                    Enter(Step.StepSoundEnding);
                }
                else if (Elapsed() > InstanceTime)
                {
                    TestDriver.Finish(false, "a sound got no instance");
                }
                break;

            case Step.StepSoundEnding:
                if (ClientSoundManager.Current.GetPlayingSoundCount() == 0 && Require(s_instance).IsFinished())
                {
                    LetGo();
                    if (++s_oneShot < s_oneShots.Length)
                    {
                        PlayOneShot();
                    }
                    else
                    {
                        OpenStream();
                    }
                }
                else if (Elapsed() > s_soundLength + EndSlack)
                {
                    TestDriver.Finish(false, "a sound played on past its length");
                }
                break;

            case Step.StepStreamPlaying:
                if (s_stream?.Status == StreamStatus.Playing)
                {
                    Enter(Step.StepStreamLooping);
                }
                else if (Elapsed() > InstanceTime)
                {
                    TestDriver.Finish(false, "the stream does not play");
                }
                break;

            case Step.StepStreamLooping:
                if (Elapsed() < s_streamLength * 3 / 2)
                {
                    break;
                }
                if (s_stream?.Status != StreamStatus.Playing)
                {
                    TestDriver.Finish(false, "the looping stream stopped");
                    break;
                }
                s_stream.Stop();
                if (s_stream?.Status != StreamStatus.Stopped)
                {
                    TestDriver.Finish(false, "the stream did not stop");
                    break;
                }
                s_stream.Restart();
                if (s_stream?.Status != StreamStatus.Playing)
                {
                    TestDriver.Finish(false, "the stream did not restart");
                    break;
                }
                s_stream.Dispose();
                if (s_stream.Status != StreamStatus.Invalid)
                {
                    TestDriver.Finish(false, "the stream did not close");
                    break;
                }
                s_stream = null;
                TestDriver.Report("stream looped, stopped, restarted and closed");

                Sound.PauseAll();
                Sound.ResumeAll();
                {
                    TestDriver.Report($"Liberty.Audio: {(AudioStatistics.Archetypes)} archetypes, {(AudioStatistics.StreamsOpened)} streams");
                }
                Enter(Step.StepDone);
                TestDriver.Finish(true, null);
                break;

            case Step.StepDone:
                break;
        }
    }

    internal static string? CheckAudio()
    {
        (string name, int count)[] failures = new (string name, int count)[]
        {
            ("archetypeFailures", AudioStatistics.ArchetypeFailures),
            ("decodeFailures", AudioStatistics.DecodeFailures),
            ("voiceFailures", AudioStatistics.VoiceFailures),
            ("streamFailures", AudioStatistics.StreamFailures),
        };
        if (!AudioStatistics.EngineRunning)
        {
            return "audio: engineRunning is 0";
        }
        foreach ((string name, int count) failure in failures)
        {
            if (failure.count > 0)
            {
                return $"audio: {failure.name} is {failure.count}";
            }
        }
        return null;
    }
}
