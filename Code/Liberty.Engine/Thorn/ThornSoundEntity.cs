namespace Liberty.Engine.Thorn;

public sealed class ThornSoundEntity : ThornEntity
{
    public ThornAudioProperties Properties = new() { MinimumDistance = 1.0f, MaximumDistance = 1.0e9f, InsideConeAngle = 360, OutsideConeAngle = 360 };

    internal ThornAudioProperties Current;

    internal override void Initialize() => Current = Properties;

    internal void SetProperties(in ThornAudioProperties properties)
    {
        Current = properties;
        Control?.SetProperties(Current, PropertySet<AudioPropertyIndex>.All);
    }

    internal ThornAudioProperties GetProperties()
    {
        if (Control != null)
        {
            Current = Control.GetProperties(Current, PropertySet<AudioPropertyIndex>.All);
        }
        return Current;
    }
}
