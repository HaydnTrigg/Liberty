using System;
using System.Diagnostics;
using System.IO;
using Liberty.Audio;
using Liberty.Client.Audio;
using Liberty.Engine.Scene;
using Liberty.Files.Profile;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Client;

internal static class DALibrary
{
    private const StringId WarningSoundInitFailed = (StringId)211;

    private const float DefaultStreamerBufferTime = 0.0f;

    private static bool SetConfiguration()
    {
        if (File.Exists("DACOM.INI"))
        {
            return ProfileFile.OpenDacom("DACOM.INI");
        }

        string path = Path.Combine(AppContext.BaseDirectory, "DACOM.INI");

        return ProfileFile.OpenDacom(path);
    }

    private static bool StartSound()
    {
        bool started = AudioEngine.Start(ClientMain.Muted);

        if (ClientSoundManager.IsAvailable)
        {
            if (!ClientSoundManager.Current.Startup())
            {
                started = false;
                ClientSoundManager.Current.Shutdown();
                ClientSoundManager.Current = null;
            }
        }

        ClientStreamer.Started = Streamer.Initialize(DefaultStreamerBufferTime);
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

        bool result = true;

        if (RenderPipeline.Create(ProfileFile.Dacom.Section("RenderPipeline")) is not { } pipeline)
        {
            ClientMain.FatalError(ClientMain.NoDirectXTextId, null);
            return false;
        }
        RenderHost.Start(pipeline, new TextureLibrary(ProfileFile.Dacom.Section("TextureLibrary"),
            ProfileFile.Dacom.Section("TextureFormatMaps"), pipeline));
        ClientSoundManager.Current = new ClientSoundManager();

        if (!StartSound())
        {
            result = ClientMain.CriticalWarning(WarningSoundInitFailed, null);
        }

        SceneEngine engine = new();
        EngineHost.Engine = engine;
        engine.AddComponent(RenderHost.CreateDeformables(engine));
        engine.AddComponent(RenderHost.Renderer);
        engine.AddComponent(RenderHost.Wires);

        return result;
    }

    internal static void Shutdown()
    {
        if (RenderHost.Started)
        {
            RenderHost.Alchemy.Runtime.EffectLibrary.Shutdown();
            RenderHost.Alchemy.Nodes.ClearNodes();
        }

        if (ClientStreamer.Started)
        {
            Streamer.Shutdown();
            ClientStreamer.Started = false;
        }

        if (ClientSoundManager.IsAvailable)
        {
            ClientSoundManager.Current.Shutdown();
            ClientSoundManager.Current = null;
        }
        AudioEngine.Stop();

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.Dispose();
            RenderHost.Stop();
        }
    }
}
