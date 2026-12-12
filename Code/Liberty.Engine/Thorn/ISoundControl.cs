namespace Liberty.Engine.Thorn;

public interface ISoundControl
{
    bool StartSound(ThornSoundEvent sound, uint time);

    void StopSound();

    void SetProperties(ThornAudioProperties properties, AudioProperties propertyMask);

    void GetProperties(ref ThornAudioProperties properties, AudioProperties propertyMask);
}
