using System;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ThornSound : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public override bool IsBackground()
    {
        return IsBackgroundMusic || IsBackgroundAmbience;
    }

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

    public Csys Frame = new();

    internal const string TrentLinePrefix = "$BGCS_Trent_";

    public ThornSound(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Name = null;
        Speaker = null;
        IsVoiceLine = false;
        Spatial = false;
        IsBackgroundAmbience = false;
        IsBackgroundMusic = false;
        IsRebuffLine = false;
        Archetype = null;
        Source = null;
        SequenceVolume = false;
        Attenuation = 0;
        Pan = 0;
        MinDistance = 1.0e9f;
        MaxDistance = 1.0e9f;
        InnerAngle = Sound.OpenConeAngle;
        OuterAngle = Sound.OpenConeAngle;
        OuterAttenuation = 0;
        ReverbMix = 0;
        Frame.Position = new Vector(0.0f, 0.0f, 0.0f);
        Frame.Orientation = Matrix3.Identity;
    }

    protected override void Destruct()
    {
        HeapStrings.Free(ref Name);
        HeapStrings.Free(ref Speaker);
        if (!IsBackground())
        {
            Release();
        }
        else if (Source != null)
        {
            Source.Release();
            Source = null;
        }
        base.Destruct();
    }

    public void Init(string? name, bool voice)
    {
        HeapStrings.Copy(ref this.Name, name);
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
            int count = LeadingNumber.Integer(Name[(underscore + 1)..]);
            line = Name[2..underscore] + GameRandom.Next(count);
            IsRebuffLine = false;
        }

        uint id = NicknameId.Create(line);
        VoiceProfile? profile = VoiceProfile.Find(voiceId);
        if (profile == null)
        {
            GameLog.Error($"Voice profile {voiceId} does not exist");
            return;
        }

        ArchetypeClient.SoundArchetype? found = profile.FindLine(id);
        if (found == null)
        {
            GameLog.Error($"Voice profile {profile.GetName()} ({voiceId:x}) does not support message {line}");
            return;
        }
        Archetype = found;
    }

    public void SetSpeaker(string? speaker)
    {
        if (speaker != null)
        {
            HeapStrings.Copy(ref this.Speaker, speaker);
        }
    }

    public void SetSpatial(bool value)
    {
        Spatial = value;
    }

    public override void Link(global::System.Span<ThornComponent?> components, int count)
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
        GameLog.Error($"Speaker name {Speaker} for sound {Name} in script {Script.Name} does not match any entity names, sound cannot play");
    }

    public bool IsFinished()
    {
        return Source != null && IsRebuffLine && Source.IsFinished();
    }

    public override void SetPosition(Vector position)
    {
        Frame.Position = position;
        UpdateSound();
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        Frame.Orientation = orientation;
    }

    public override void GetPosition(ref Vector position)
    {
        position = Frame.Position;
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = Frame.Orientation;
    }

    public override bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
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
                this.Source = Script.PlaySound((uint)sound.EventId, offset);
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
        float volume = ScriptSequenceController.Instance.GetVolume();
        if (IsBackground() || !SequenceVolume)
        {
            volume = 0;
        }
        if (Source != null)
        {
            Source.SetVolume(volume + Attenuation);
            Source.SetPan((float)(Pan * 100.0));
            Source.SetPosition(Frame.Position);
        }
    }

    public override void SetAttenuation(float attenuation)
    {
        ApplyAttenuation(attenuation);
        UpdateSound();
    }

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation))
        {
            ApplyAttenuation(properties.Attenuation);
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.Pan))
        {
            Pan = properties.Pan;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.MinimumDistance))
        {
            MinDistance = properties.MinimumDistance;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.MaximumDistance))
        {
            MaxDistance = properties.MaximumDistance;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.InsideConeAngle))
        {
            InnerAngle = properties.InsideConeAngle;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.OutsideConeAngle))
        {
            OuterAngle = properties.OutsideConeAngle;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.OutsideConeAttenuation))
        {
            OuterAttenuation = properties.OutsideConeAttenuation;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.ReverbMix))
        {
            ReverbMix = properties.ReverbMix;
        }
        UpdateSound();
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation))
        {
            properties.Attenuation = Attenuation;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.Pan))
        {
            properties.Pan = Pan;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.MinimumDistance))
        {
            properties.MinimumDistance = MinDistance;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.MaximumDistance))
        {
            properties.MaximumDistance = MaxDistance;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.InsideConeAngle))
        {
            properties.InsideConeAngle = InnerAngle;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.OutsideConeAngle))
        {
            properties.OutsideConeAngle = OuterAngle;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.OutsideConeAttenuation))
        {
            properties.OutsideConeAttenuation = OuterAttenuation;
        }
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.ReverbMix))
        {
            properties.ReverbMix = ReverbMix;
        }
    }
}
