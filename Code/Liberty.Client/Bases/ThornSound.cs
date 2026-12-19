using System;
using Liberty.Audio;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;
using Liberty.Files.Ini;

namespace Liberty.Client.Bases;

public class ThornSound : ThornComponent
{
    public override EngineInstance? GetInstance() => null;

    public override bool IsBackground() => IsBackgroundMusic || IsBackgroundAmbience;

    public void ApplyAttenuation(float attenuation)
    {
        Attenuation = attenuation;
        if (IsBackgroundAmbience)
        {
            ScriptSequenceController.Instance.SetVolume(attenuation);
        }
    }

    public void Release()
    {
        Script.RemoveSound(Source);
        if (Source != null)
        {
            Source.Stop();
            Source.Release();
            Source = null;
        }
    }

    public string? Name;

    public string? Speaker;

    public bool IsVoiceLine;

    public bool Spatial;

    public bool IsBackgroundAmbience;

    public bool IsBackgroundMusic;

    public bool IsRebuffLine;

    public ArchetypeClient.SoundArchetype? Archetype;

    public Sound.Source? Source;

    public bool SequenceVolume;

    public float Attenuation;

    public float Pan;

    public float MinDistance;

    public float MaxDistance;

    public uint InnerAngle;

    public uint OuterAngle;

    public float OuterAttenuation;

    public float ReverbMix;

    public readonly Csys Frame = new();

    internal const string TrentLinePrefix = "$BGCS_Trent_";

    public ThornSound(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity)
    {
        Name = null;
        Speaker = null;
        IsVoiceLine = false;
        IsRebuffLine = false;
        Archetype = null;
        Source = null;
        SequenceVolume = false;
        Attenuation = 0;
        Pan = 0;
        MinDistance = 1.0e9f;
        MaxDistance = 1.0e9f;
        InnerAngle = SoundCone.FullAngle;
        OuterAngle = SoundCone.FullAngle;
        OuterAttenuation = 0;
        ReverbMix = 0;
        Frame.Position = new Vector(0.0f, 0.0f, 0.0f);
        Frame.Orientation = Matrix3.Identity;
    }

    public override void Delete()
    {
        Name = null;
        Speaker = null;
        if (!IsBackground())
        {
            Release();
        }
        else if (Source != null)
        {
            Source.Release();
            Source = null;
        }
        base.Delete();
    }

    public void Init(string? name, bool voice)
    {
        this.Name = name;
        this.IsVoiceLine = voice;
        if (string.Equals(name, ThornScript.BackgroundAmbient, StringComparison.OrdinalIgnoreCase))
        {
            IsBackgroundAmbience = true;
            Sound.GetAmbience(ref Source);
            return;
        }
        if (string.Equals(name, ThornScript.BackgroundMusic, StringComparison.OrdinalIgnoreCase))
        {
            IsBackgroundMusic = true;
            Sound.GetMusic(ref Source);
            return;
        }
        if (!this.IsVoiceLine && this.Name != null && this.Name.Length != 0)
        {
            Archetype = ArchetypeClient.IniSound.Find(new IdString(this.Name));
        }
    }

    public void LoadVoice(uint voiceId, CharacterObject character)
    {
        if (!IsVoiceLine || Name == null || Name.Length == 0)
        {
            return;
        }

        string? line = Name;
        if (string.Equals(Name, CharacterObject.BaseNameLine, StringComparison.OrdinalIgnoreCase) || string.Equals(Name, CharacterObject.BaseRunByLine, StringComparison.OrdinalIgnoreCase) || string.Equals(Name, CharacterObject.MyFactionMaleLine, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Name, CharacterObject.MyFactionFemaleLine, StringComparison.OrdinalIgnoreCase))
        {
            line = character.GetLine(Name);
            IsRebuffLine = false;
        }
        if (string.Equals(Name, CharacterObject.FactionRebuffMaleLine, StringComparison.OrdinalIgnoreCase) || string.Equals(Name, CharacterObject.FactionRebuffFemaleLine, StringComparison.OrdinalIgnoreCase))
        {
            line = character.GetLine(Name);
            IsRebuffLine = true;
        }

        if (Name.StartsWith(TrentLinePrefix, StringComparison.OrdinalIgnoreCase))
        {
            int underscore = Name.LastIndexOf('_');
            int count = Numbers.ParseClampedInt(Name.AsSpan(underscore + 1));
            line = Name[2..underscore] + GameRandom.Next(count);
            IsRebuffLine = false;
        }

        uint id = NicknameId.Create(line);
        if (VoiceProfile.Find(voiceId) is not { } profile)
        {
            Log.Error($"Voice profile {voiceId} does not exist");
            return;
        }

        if (profile.FindLine(id) is not { } found)
        {
            Log.Error($"Voice profile {profile.GetName()} ({voiceId:x}) does not support message {line}");
            return;
        }
        Archetype = found;
    }

    public void SetSpeaker(string? speaker)
    {
        if (speaker != null)
        {
            this.Speaker = speaker;
        }
    }

    public override void Link(Span<ThornComponent?> components, int count)
    {
        if (!IsVoiceLine)
        {
            return;
        }

        uint voiceId = 0;
        CharacterObject? character = null;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            if (components[entityIndex] is ThornComponent component && component.GetSpeaker(Speaker, ref voiceId, ref character))
            {
                LoadVoice(voiceId, character);
                return;
            }
        }
        Log.Error($"Speaker name {Speaker} for sound {Name} in script {Script.Name} does not match any entity names, sound cannot play");
    }

    public bool IsFinished() => Source != null && IsRebuffLine && Source.IsFinished();

    public override void SetPosition(Vector position)
    {
        Frame.Position = position;
        UpdateSound();
    }

    public override void SetOrientation(Matrix3 orientation) => Frame.Orientation = orientation;

    public override Vector GetPosition(Vector position) => Frame.Position;

    public override Matrix3 GetOrientation(Matrix3 orientation) => Frame.Orientation;

    public override bool StartSound(ThornSoundEvent sound, uint time)
    {
        StopSound();
        if (Script.Finished)
        {
            return true;
        }

        int offset = (int)(sound.StartTime - sound.EventTime + time);
        if (Archetype != null)
        {
            if (!Archetype.IsStreamed())
            {
                PlayOptions parameters = new PlayOptions();
                parameters.Streamed = false;
                parameters.Is3d = Spatial;
                parameters.Loop = sound.Loop;
                parameters.OffsetMilliseconds = offset;
                Sound.Play(Archetype, parameters, ref this.Source, false);
            }
            else
            {
                this.Source = Script.PlaySound(sound, offset);
            }
        }
        UpdateSound();
        return true;
    }

    public override void StopSound()
    {
        if (!IsBackground())
        {
            Release();
        }
    }

    public override void UpdateSound()
    {
        float volume = ScriptSequenceController.Instance.Volume;
        if (IsBackground() || !SequenceVolume)
        {
            volume = 0;
        }
        if (Source != null)
        {
            Source.SetVolume(volume + Attenuation);
            Source.SetPan(Pan);
            Source.SetPosition(Frame.Position);
        }
    }

    public override void SetAttenuation(float attenuation)
    {
        ApplyAttenuation(attenuation);
        UpdateSound();
    }

    public override void SetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(AudioPropertyIndex.Attenuation))
        {
            ApplyAttenuation(properties.Attenuation);
        }
        if (propertyMask.Contains(AudioPropertyIndex.Pan))
        {
            Pan = properties.Pan;
        }
        if (propertyMask.Contains(AudioPropertyIndex.MinimumDistance))
        {
            MinDistance = properties.MinimumDistance;
        }
        if (propertyMask.Contains(AudioPropertyIndex.MaximumDistance))
        {
            MaxDistance = properties.MaximumDistance;
        }
        if (propertyMask.Contains(AudioPropertyIndex.InsideConeAngle))
        {
            InnerAngle = properties.InsideConeAngle;
        }
        if (propertyMask.Contains(AudioPropertyIndex.OutsideConeAngle))
        {
            OuterAngle = properties.OutsideConeAngle;
        }
        if (propertyMask.Contains(AudioPropertyIndex.OutsideConeAttenuation))
        {
            OuterAttenuation = properties.OutsideConeAttenuation;
        }
        if (propertyMask.Contains(AudioPropertyIndex.ReverbMix))
        {
            ReverbMix = properties.ReverbMix;
        }
        UpdateSound();
    }

    public override ThornAudioProperties GetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(AudioPropertyIndex.Attenuation))
        {
            properties.Attenuation = Attenuation;
        }
        if (propertyMask.Contains(AudioPropertyIndex.Pan))
        {
            properties.Pan = Pan;
        }
        if (propertyMask.Contains(AudioPropertyIndex.MinimumDistance))
        {
            properties.MinimumDistance = MinDistance;
        }
        if (propertyMask.Contains(AudioPropertyIndex.MaximumDistance))
        {
            properties.MaximumDistance = MaxDistance;
        }
        if (propertyMask.Contains(AudioPropertyIndex.InsideConeAngle))
        {
            properties.InsideConeAngle = InnerAngle;
        }
        if (propertyMask.Contains(AudioPropertyIndex.OutsideConeAngle))
        {
            properties.OutsideConeAngle = OuterAngle;
        }
        if (propertyMask.Contains(AudioPropertyIndex.OutsideConeAttenuation))
        {
            properties.OutsideConeAttenuation = OuterAttenuation;
        }
        if (propertyMask.Contains(AudioPropertyIndex.ReverbMix))
        {
            properties.ReverbMix = ReverbMix;
        }
        return properties;
    }
}
