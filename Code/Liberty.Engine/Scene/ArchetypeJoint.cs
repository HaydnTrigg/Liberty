namespace Liberty.Engine.Scene;

public sealed class ArchetypeJoint(ArchetypePart parent, ArchetypePart child, JointInfo info)
{
    public ArchetypePart Parent { get; } = parent;

    public ArchetypePart Child { get; } = child;

    public JointInfo Info { get; } = info;
}
