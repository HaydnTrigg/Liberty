namespace Liberty.Engine.Thorn;

public interface ISoundControl : IThornComponent
{
    bool StartSound(ThornSoundEvent sound, uint time);

    void StopSound();

    void SetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask);

    void GetProperties(ref ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask);
}
