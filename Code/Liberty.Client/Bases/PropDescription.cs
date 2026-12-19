using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Bases;

public class PropDescription
{
    public string? Archetype = "";

    public string RequiredArchetype => Archetype ?? throw new InvalidOperationException("The prop has no template name.");
    public string? Name = "";
    public PetalCategory Category;
    public readonly Csys Csys = new();
    [AllowNull]
    public string Loadout { get => field ?? throw new InvalidOperationException("The prop has no loadout name."); set; } = "";

    public PropDescription()
    {
        Category = PetalCategory.None;
        Csys.SetIdentity();
    }
}
