using Liberty.Client.Audio;

namespace Liberty.Client.Common;

public class VoiceMessage : ArchetypeClient.VoiceMessageArchetype
{
    public VoiceMessage(ArchetypeClient.VoiceArchetype? voice)
    {
        Handle = -1;
        this.Voice = voice;
        Priority = 0;
        Attenuation = 0;
        ReferenceCount = 0;
    }

    public int Handle;
    public ArchetypeClient.VoiceArchetype? Voice;
    public sbyte Priority;
    public sbyte Attenuation;
    public short ReferenceCount;

    public void CopyFrom(VoiceMessage other)
    {
        Nickname = other.Nickname;
        Handle = other.Handle;
        Voice = other.Voice;
        Priority = other.Priority;
        Attenuation = other.Attenuation;
        ReferenceCount = other.ReferenceCount;
    }

    public VoiceMessage()
    {
        Handle = -1;
        Voice = null;
        Priority = 0;
        Attenuation = 0;
        ReferenceCount = 0;
    }

    public override int GetHandle()
    {
        return Handle;
    }

    public override string? GetFile()
    {
        return Voice!.GetFile(Nickname.Id);
    }

    public override int GetSoundType()
    {
        return SoundType;
    }

    public override bool AddRef()
    {
        if (Handle == -1)
        {
            global::Liberty.Files.FileSystems.FileSystem? utfFile = Voice!.Open();
            Handle = CreateHandle(this, utfFile);
            if (utfFile != null)
            {
                utfFile.Release();
            }
        }

        ReferenceCount++;
        return Handle != -1;
    }

    public override int Release()
    {
        if (ReferenceCount != 0)
        {
            ReferenceCount--;
        }

        if (ReferenceCount <= 0 && Handle != -1)
        {
            ClientSoundManager.Current!.DestroyArchetype(Handle);
            Handle = -1;
        }

        return ReferenceCount;
    }

    public override int GetReferenceCount()
    {
        return ReferenceCount;
    }

    public override int GetAttenuation()
    {
        return Attenuation;
    }

    public override float GetMinDistance()
    {
        return -1.0f;
    }

    public override float GetMaxDistance()
    {
        return -1.0f;
    }

    public override bool IsStreamed()
    {
        return false;
    }

    public override bool Is2dSound()
    {
        return true;
    }

    public override float GetPitch()
    {
        return 0.0f;
    }

    public override ArchetypeClient.SoundArchetype? GetLodSound()
    {
        return this;
    }

    public override int GetPriority()
    {
        return Priority;
    }

    internal const int SoundType = 2;
}
