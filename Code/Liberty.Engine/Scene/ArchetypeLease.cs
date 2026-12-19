using System;

namespace Liberty.Engine.Scene;

public sealed class ArchetypeLease : IDisposable
{
    private SceneEngine? _engine;

    internal ArchetypeLease(SceneEngine engine, EngineArchetype archetype)
    {
        _engine = engine;
        Archetype = archetype;
    }

    public EngineArchetype Archetype { get; }

    public void Dispose()
    {
        _engine?.ReleaseArchetype(Archetype);
        _engine = null;
    }
}
