using System;
using System.Diagnostics;
using System.IO;
using Liberty.Client.Audio;

namespace Liberty.Client;

internal static class DALibrary
{
    private const uint WarningSoundInitFailed = 211;

    private const float DefaultStreamerBufferTime = 0.0f;

    private static bool SetConfiguration()
    {
        if (File.Exists("DACOM.INI"))
        {
            return global::Liberty.Files.Profile.ProfileFile.OpenDacom("DACOM.INI");
        }

        string path = Path.Combine(AppContext.BaseDirectory, "DACOM.INI");

        return global::Liberty.Files.Profile.ProfileFile.OpenDacom(path);
    }

    private static string ProfileLines(string name)
    {
        global::Liberty.Files.Profile.ProfileSection? section = global::Liberty.Files.Profile.ProfileFile.Dacom?.Section(name);
        return section != null ? string.Join("\n", section.Lines) : "";
    }

    private static bool StartSound()
    {
        bool started = true;

        if (ClientSoundManager.Current != null)
        {
            if (!ClientSoundManager.Current.Startup(ClientSoundManager.Use2DHardware | ClientSoundManager.Use3DHardware |
                ClientSoundManager.UseRightHandedSystem | ClientSoundManager.Use3DSoftwareLight))
            {
                started = false;
                ClientSoundManager.Current.Shutdown();
                ClientSoundManager.Current = null;
            }
        }

        ClientStreamer.Started = global::Liberty.Audio.Streamer.Initialize(DefaultStreamerBufferTime);
        if (!ClientStreamer.Started)
        {
            started = false;
        }

        return started;
    }

    internal static bool Startup()
    {
        if (!SetConfiguration())
        {
            Debug.Write("ERROR: creating DACOM with INI file\n");
            return false;
        }

        EngineHost.Start(server: false);

        bool result = true;

        RenderHost.Start(new global::Liberty.Graphics.RenderPipeline());
        _ = RenderHost.Meshes;
        ClientSoundManager.Current = new ClientSoundManager();
        RenderHost.Textures = new global::Liberty.Graphics.Textures.TextureLibrary(ProfileLines("TextureLibrary"), ProfileLines("TextureFormatMaps"), RenderHost.Pipeline);
        _ = RenderHost.Animations;
        _ = RenderHost.Batcher;
        RenderHost.Alchemy = AlchemyEntryPoints.Create(() => RenderHost.Textures);

        if (!StartSound())
        {
            result = ClientMain.CriticalWarning(WarningSoundInitFailed, null);
        }

        global::Liberty.Engine.Scene.SceneEngine engine = new();
        EngineHost.Engine = engine;
        engine.AddComponent("Animation", new global::Liberty.Engine.Scene.Animation.AnimationComponent());
        engine.AddComponent("Hardpoint", new global::Liberty.Engine.Scene.Hardpoints());
        engine.AddComponent("Deformable", RenderHost.Deformables);
        engine.AddComponent("RenderManager", new global::Liberty.Rendering.RenderManagerComponent(RenderHost.Renderer));
        engine.AddComponent("FLAppearance", new global::Liberty.Rendering.AppearanceComponent(RenderHost.Appearance));
        engine.AddComponent("VMeshWire", new global::Liberty.Rendering.VMeshWireComponent(RenderHost.Wires));

        EngineHost.FindComponents();

        return result;
    }

    internal static void Shutdown()
    {
        if (RenderHost.Alchemy?.Runtime.EffectLibrary != null)
        {
            RenderHost.Alchemy.Runtime.EffectLibrary.Shutdown();
        }

        EngineHost.Release();

        RenderHost.Textures = null;

        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.Nodes.ClearNodes();
            RenderHost.Alchemy.ReleaseVertexBuffer();
            RenderHost.Alchemy = null;
        }

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.CleanupVertexBuffers();
        }

        if (ClientStreamer.Started)
        {
            global::Liberty.Audio.Streamer.Shutdown();
            ClientStreamer.Started = false;
        }

        if (ClientSoundManager.Current != null)
        {
            ClientSoundManager.Current.Shutdown();
            ClientSoundManager.Current = null;
        }

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.Shutdown();
            RenderHost.Stop();
        }

        EngineHost.Stop();
    }
}
