using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Rendering.Alchemy;

namespace Liberty.Client.Bases;

public class AlchemyEffect
{
    public FxEffect? Effect;

    [AllowNull]
    public VisualEffectArchetype Archetype { get => field ?? throw new InvalidOperationException("The effect has no archetype."); set; }

    public bool Start(VisualEffectArchetype? effectArchetype)
    {
        if (!RenderHost.Started)
        {
            return false;
        }

        Archetype = effectArchetype;
        Archetype.AddRef();

        FxNode node = RenderHost.Alchemy.CreateNode();
        if ((Effect = RenderHost.Alchemy.Runtime.EffectLibrary.Create(node, (uint)Archetype.EffectCrc)) != null)
        {
            FxNode @object;
            @object = RenderHost.Alchemy.Root;
            RenderHost.Alchemy.AddNode(@object, node);
            node.Release();
            return true;
        }

        Log.Error($"ParticleEffect could not create Alchemy effect ({(string)Archetype.Nickname})");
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
            Effect.Dispose();
            Effect = null;
            Archetype.Release();
            Archetype = null;
        }
    }

    public void Draw(IRenderCamera camera)
    {
        if (Effect != null && ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            if (Effect.GetBounds(out FxSphere bounds) && EngineCamera.IsSphereVisible(camera, bounds.Center, bounds.Radius))
            {
                Effect.Draw(camera);
            }
        }
    }
}
