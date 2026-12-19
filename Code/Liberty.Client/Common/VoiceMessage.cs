using Liberty.Audio;
using Liberty.Client.Audio;
using Liberty.Files.Utf;

namespace Liberty.Client.Common;

public class VoiceMessage : ArchetypeClient.VoiceMessageArchetype
{
    public VoiceMessage(ArchetypeClient.VoiceArchetype voice) => this.Voice = voice;

    public SoundArchetype? Loaded;
    public ArchetypeClient.VoiceArchetype Voice;
    public sbyte Priority;
    public sbyte Attenuation;
    public short ReferenceCount;

    public void CopyFrom(VoiceMessage other)
    {
        Nickname = other.Nickname;
        Loaded = other.Loaded;
        Voice = other.Voice;
        Priority = other.Priority;
        Attenuation = other.Attenuation;
        ReferenceCount = other.ReferenceCount;
    }

    public override SoundArchetype? GetLoaded() => Loaded;

    public override string GetFile() => Voice.GetFile(Nickname.Id);

    public override SoundClass GetSoundType() => SoundClass.Voice;

    public override bool AddRef()
    {
        if (Loaded == null)
        {
            using UtfArchive? archive = Voice.Open();
            Loaded = Load(this, archive);
        }

        ReferenceCount++;
        return Loaded != null;
    }

    public override int Release()
    {
        if (ReferenceCount != 0)
        {
            ReferenceCount--;
        }

        if (ReferenceCount <= 0 && Loaded != null)
        {
            ClientSoundManager.Current.DestroyArchetype(Loaded);
            Loaded = null;
        }

        return ReferenceCount;
    }

    public override int GetReferenceCount() => ReferenceCount;

    public override int GetAttenuation() => Attenuation;

    public override float GetMinDistance() => -1.0f;

    public override float GetMaxDistance() => -1.0f;

    public override bool IsStreamed() => false;

    public override bool Is2dSound() => true;

    public override float GetPitch() => 0.0f;

    public override ArchetypeClient.SoundArchetype? GetLodSound() => this;

    public override int GetPriority() => Priority;
}
