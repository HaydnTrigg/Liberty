using System;
using Liberty.Engine.Components;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;
using Liberty.Files.Utf;

namespace Liberty.Game.Runtime;

public static class DALib
{
    public static readonly Guid ApplicationGuid = new("A690F026-26F0-4E57-ACA0-ECF868E48D21");

    public static SceneEngine Engine { get; set; } = null!;

    public static AnimationComponent Anim { get; set; } = null!;

    public static AnimationComponent Channel { get; set; } = null!;

    public static Hardpoints Hardpoint { get; set; } = null!;

    public static FileSystem? Data { get; set; }

    public static Action<uint, string>? FatalErrorFn { get; set; }

    public static void Start(SceneEngine engine)
    {
        Engine = engine;
        Anim = engine.GetComponent<AnimationComponent>()!;
        Channel = Anim;
        Hardpoint = engine.GetComponent<Hardpoints>()!;
    }

    public static void Stop()
    {
        Engine = null!;
        Anim = null!;
        Channel = null!;
        Hardpoint = null!;
    }

    public static bool StartupServer(string iniFile)
    {
        if (!System.IO.File.Exists(iniFile))
        {
            System.Diagnostics.Debug.Write("ERROR: creating DACOM with INI file\n");
            return false;
        }

        EngineHost.Start(server: true);

        SceneEngine engine = new();
        engine.AddComponent("Animation", new AnimationComponent());
        engine.AddComponent("Hardpoint", new Hardpoints());
        engine.AddComponent("RenderManager", new ServerRenderManager(engine));
        EngineHost.Engine ??= engine;
        Start(engine);
        return true;
    }

    public static void ShutdownServer()
    {
        System.Diagnostics.Debug.Write("DALib::Shutdown () ENTER\n");
        if (ReferenceEquals(EngineHost.Engine, Engine))
        {
            EngineHost.Engine = null;
        }
        Stop();
        EngineHost.Stop();
        System.Diagnostics.Debug.Write("DALib::Shutdown () EXIT\n");
    }

    private sealed class ServerRenderManager(SceneEngine engine) : IEngineComponent
    {
        private readonly MeshBoundsComponent bounds = new(engine);

        public bool Initialize(SceneEngine scene) => true;

        public void CreateArchetype(int archetype, FileSystem files)
        {
            if (files is UtfFileSystem utf)
            {
                bounds.CreateArchetype(archetype, utf.CurrentEntry);
            }
        }

        public void DestroyArchetype(int archetype) => bounds.DestroyArchetype(archetype);

        public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

        public void CreateInstance(int instance, int archetype) => bounds.CreateInstance(instance, archetype);

        public void DestroyInstance(int instance) => bounds.DestroyInstance(instance);

        public void UpdateInstance(int instance, float dt)
        {
        }
    }

    public static void OpenData(string path)
    {
        FileSystemFactory.Create(new OpenDescription(path, "DOS"), out FileSystem? file_system);
        Data = file_system;
    }

    public static void CloseData()
    {
        Data?.Release();
        Data = null;
    }
}
