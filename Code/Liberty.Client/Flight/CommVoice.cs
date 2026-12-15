using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class CommVoice
{
    public CommVoice()
    {
        Reset();
    }

    protected virtual void Destruct()
    {
        Stop();
        SenderObject.Delete();
    }

    public void Delete() => Destruct();

    public bool SenderLost()
    {
        return WaitsForSender && SenderObject.Get() == null;
    }

    public Watcher<SimpleObject> SenderObject = new();
    public bool WaitsForSender;
    public Sound.Source? StaticSource;
    public float SilentTimeLeft;
    public bool HoldsDucking;
    public float Volume;
    public float DuckingLevel;
    public bool Panned;
    internal List<CommLine> _lines = [];
    public int CurrentLineIndex = 0;

    internal static void ReleaseSource(ref Sound.Source? source)
    {
        if (source != null)
        {
            source.Stop();
            source.Release();
            source = null;
        }
    }

    public void Reset()
    {
        SenderObject.CopyFrom((SimpleObject?)null);
        WaitsForSender = true;
        StaticSource = null;
        SilentTimeLeft = 0.0f;
        HoldsDucking = false;
        Volume = 0.0f;
        DuckingLevel = 0.0f;
        Panned = true;
    }

    public void ClearLines()
    {
        foreach (CommLine line in _lines)
        {
            if (line.Sound != null && line.Loaded)
            {
                line.Sound.Release();
                line.Loaded = false;
            }
            ReleaseSource(ref line.Source);
        }
        _lines.Clear();
    }

    public void Stop()
    {
        ReleaseSource(ref StaticSource);
        ClearLines();
        if (HoldsDucking)
        {
            Sound.DuckEnd();
            HudReceiver.s_ducking.Release();
            HoldsDucking = false;
        }
        Reset();
    }

    internal void PlayLine(CommLine line)
    {
        PlayOptions options = new PlayOptions();
        options.VolumeDecibels = Volume + DuckingLevel;
        if (Sound.Play(line.Sound, options, ref line.Source, false))
        {
            line.Source.Type = SoundClass.Voice;
            line.Source.SetVolume(Volume + DuckingLevel);
        }
        else
        {
            SilentTimeLeft = 3.0f;
        }
    }

    public float GetPan(float x, float y, float z)
    {
        float distance = global::System.MathF.Sqrt(x * x + y * y);
        if (distance < global::System.MathF.Abs(z * (MathConstants.Pi / 18.0f)))
        {
            return 0.0f;
        }
        if (distance <= 0.1)
        {
            return 0.0f;
        }
        float scale = 1.0f / distance;
        x *= scale;
        y *= scale;
        if (y < 0.0)
        {
            y = -y;
        }
        float range = (float)(Sound.SpaceflightDialoguePanRange * (1.0 / 180.0));
        float angle = global::System.MathF.Atan2(-x, y) * range;
        float sine = -global::System.MathF.Sin(angle);
        float cosine = global::System.MathF.Cos(angle);
        float factor = Sound.SpaceflightDialoguePanFactor;
        float minimum = (float)(factor * 0.01);
        if (cosine < minimum)
        {
            cosine = minimum;
        }
        return (float)(factor * sine * 100.0 / cosine);
    }

    public void UpdateVoice(float delta)
    {
        if (SenderLost() || _lines.Count == 0)
        {
            Stop();
            return;
        }

        CommLine line = _lines[CurrentLineIndex];
        float pan = 0.0f;
        if (!Space.IsScriptCameraSet() && Panned)
        {
            global::Liberty.Engine.Cameras.IRenderCamera? camera = EngineCamera.GetCurrent();
            if (SenderObject.Get() is { } speaker && camera != null)
            {
                Vector offset = speaker.GetPosition() - camera.Position;
                Matrix3 orientation = camera.Orientation;
                float x = Vector.Dot(offset, orientation.GetI());
                float y = -Vector.Dot(offset, orientation.GetJ());
                float z = Vector.Dot(offset, orientation.GetK());
                pan = GetPan(x, y, z);
            }
        }
        if (line.Source != null)
        {
            line.Source.SetPan(pan);
            line.Source.SetVolume(DuckingLevel + Volume);
        }

        if (line.Source != null && line.Source.IsFinished())
        {
            if (++CurrentLineIndex == _lines.Count)
            {
                Stop();
            }
            else
            {
                PlayLine(_lines[CurrentLineIndex]);
            }
        }
        else if (SilentTimeLeft > 0.0f)
        {
            SilentTimeLeft -= delta;
            if (SilentTimeLeft < 0.0f)
            {
                Stop();
            }
        }
    }

    public void Play(RadioMessage message, bool playStatic, bool duck, bool pan, ref ObjectId sender, ref ObjectId receiver, ref uint lastLine)
    {
        sender = ObjectId.None;
        receiver = ObjectId.None;
        lastLine = 0;
        Volume = message.Volume;
        Panned = pan;
        VoiceProfile? profile = VoiceProfile.Find(message.Voice);
        ClearLines();

        global::System.Span<int> order = stackalloc int[RadioMessage.MaxLines];
        int orderCount = 0;
        if (message.Type != StringId.None)
        {
            string text = "";
            if (ResourceStrings.Load(message.Type, ref text, 256) != 0)
            {
                int cursor = 0;
                while (orderCount < RadioMessage.MaxLines)
                {
                    while (cursor < text.Length && text[cursor] is ' ' or '\t' or ',')
                    {
                        cursor++;
                    }
                    int start = cursor;
                    while (cursor < text.Length && char.IsAsciiDigit(text[cursor]))
                    {
                        cursor++;
                    }
                    if (cursor == start)
                    {
                        break;
                    }
                    order[orderCount++] = int.Parse(text.AsSpan(start, cursor - start), CultureInfo.InvariantCulture);
                }
            }
            else
            {
                GameLog.Error($"Error loading resource string {message.Type:d}");
            }
        }
        else
        {
            if (message.LineCount > 1)
            {
                GameLog.Warning(
                    $"No permutation for comm, playing {message.LineCount} messages in order");
            }
            for (int lineIndex = 0; lineIndex < message.LineCount; lineIndex++)
            {
                order[lineIndex] = lineIndex;
            }
            orderCount = message.LineCount;
        }

        uint lastLineId = 0;
        for (int lineIndex = 0; lineIndex < message.LineCount; lineIndex++)
        {
            if (lineIndex >= orderCount)
            {
                GameLog.Warning(
                    $"Comm message index {lineIndex} is >= permutation size {orderCount}, skipping message part");
                continue;
            }
            int index = order[lineIndex];
            if (index < 0 || index >= message.LineCount)
            {
                GameLog.Warning(
                    $"Ignoring comm sequence permutation index {index} which is >= message count {message.LineCount}");
                continue;
            }
            uint id = message.Lines[index];
            VoiceProfile voice = profile ?? throw new InvalidOperationException("The message's voice profile is unknown.");
            ArchetypeClient.SoundArchetype? sound = voice.FindLine(id);
            if (sound == null)
            {
                GameLog.Warning(
                    $"invalid MSG id ({id}) for voice profile ({voice.GetName()})");
                continue;
            }
            CommLine line = new CommLine();
            line.Sound = sound;
            line.Source = null;
            line.Loaded = false;
            _lines.Add(line);
            lastLineId = id;
        }

        if (_lines.Count == 0)
        {
            return;
        }

        sender = message.Sender;
        receiver = message.Receiver;
        lastLine = lastLineId;
        if (message.Sender != ObjectId.None)
        {
            SenderObject.CopyFrom(EquippedObject.Cast(ObjectDatabase.FindById(message.Sender, ObjectKind.Any)));
            WaitsForSender = true;
        }
        else
        {
            SenderObject.CopyFrom((SimpleObject?)null);
            WaitsForSender = false;
        }
        SilentTimeLeft = 0.0f;
        CurrentLineIndex = 0;
        PlayLine(_lines[CurrentLineIndex]);
        if (duck)
        {
            Sound.DuckBegin();
            HudReceiver.s_ducking.Hold();
            HoldsDucking = true;
        }
        if (playStatic)
        {
            ArchetypeClient.SoundArchetype? sound = ArchetypeClient.IniSound.Find(new IdString("comm_static_1"));
            if (Sound.Play(sound, null, ref StaticSource, false))
            {
                StaticSource.Type = SoundClass.Voice;
            }
        }
    }
}
