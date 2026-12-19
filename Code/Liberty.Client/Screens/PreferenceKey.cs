using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class PreferenceKey
{
    public readonly KeyBinding FirstKey = new();
    public readonly KeyBinding SecondKey = new();
    public StringId NameIds;
    public StringId DescriptionIds;
    public UserCommand CommandId;
    public BoundKeys BoundKeys;
    public bool Changeable;

    public PreferenceKey Clone()
    {
        PreferenceKey copy = new PreferenceKey();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PreferenceKey other)
    {
        FirstKey.Key = other.FirstKey.Key;
        FirstKey.Modifiers = other.FirstKey.Modifiers;
        SecondKey.Key = other.SecondKey.Key;
        SecondKey.Modifiers = other.SecondKey.Modifiers;
        NameIds = other.NameIds;
        DescriptionIds = other.DescriptionIds;
        CommandId = other.CommandId;
        BoundKeys = other.BoundKeys;
        Changeable = other.Changeable;
    }
}
