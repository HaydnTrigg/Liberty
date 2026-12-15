namespace Liberty.Game.Content;

public class SolarFormationEntry
{
    public SolarFormationEntry(bool required, in Transform transform, SolarKind kind)
    {
        this.Required = required;
        this.Transform = transform;
        this.Kind = kind;
    }

    public bool Required;
    public Transform Transform = Transform.Identity;
    public SolarKind Kind;
}
