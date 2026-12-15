using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class AlchemyEffect
{
    public global::Liberty.Rendering.Alchemy.FxEffect? GetEffect()
    {
        return Effect;
    }

    public global::Liberty.Rendering.Alchemy.FxEffect? Effect;

    [AllowNull]
    public VisualEffectArchetype Archetype { get => field ?? throw new InvalidOperationException("The effect has no archetype."); set; }

    public bool Start(VisualEffectArchetype? effectArchetype)
    {
        if (RenderHost.Alchemy == null)
        {
            return false;
        }

        Archetype = effectArchetype;
        Archetype.AddRef();

        global::Liberty.Rendering.Alchemy.FxNode node = RenderHost.Alchemy.CreateNode();
        if ((Effect = RenderHost.Alchemy.Runtime.EffectLibrary.Create(node, (uint)Archetype.EffectCrc)) != null)
        {
            global::Liberty.Rendering.Alchemy.FxNode @object;
            @object = RenderHost.Alchemy.Root;
            RenderHost.Alchemy.AddNode(@object, node);
            node.Release();
            return true;
        }

        GameLog.Error($"ParticleEffect could not create Alchemy effect ({(string)Archetype.Nickname})");
        Archetype.Release();
        Archetype = null;
        node.Release();
        return false;
    }

    public void Stop()
    {
        if (Effect != null)
        {
            Effect.RemoveNodes();
            Effect.Release();
            Effect = null;
            Archetype.Release();
            Archetype = null;
        }
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        if (Effect != null && ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            if (Effect.GetBounds(out global::Liberty.Rendering.Alchemy.FxSphere bounds) && EngineCamera.IsSphereVisible(camera, bounds.Center, bounds.Radius))
            {
                Effect.Draw(camera);
            }
        }
    }
}
