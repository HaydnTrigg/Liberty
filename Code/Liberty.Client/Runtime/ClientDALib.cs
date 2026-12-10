
using Liberty.Audio;
using Liberty.Engine.Components;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.Profile;
using Liberty.Rendering;
using Liberty.Rendering.Characters;
using Liberty.Rendering.Interop;

namespace Liberty.Client;

public static class ClientDALib
{
    private const uint DALIB_WARNING_SOUND_INIT_FAILED = 211;

    private const uint SM_USE_2D_HARDWARE = 1;
    private const uint SM_USE_3D_HARDWARE = 2;
    private const uint SM_USE_RIGHT_HANDED_SYSTEM = 16;
    private const uint SM_USE_3D_SOFTWARE_LIGHT = 256;

    public static global::Liberty.Graphics.RenderPipeline? Pipeline { get; set; }

    public static ClientSoundManager? Sound { get; set; }

    public static bool StreamerStarted { get; set; }

    public static global::Liberty.Graphics.Textures.TextureLibrary? TextureLib { get; set; }

    public static global::Liberty.Rendering.Materials.MaterialAnimation? MatAnimLibrary { get; set; }

    public static global::Liberty.Rendering.Materials.MaterialBatcher? MaterialBatcher { get; set; }

    public static global::Liberty.Rendering.Materials.MaterialLibrary? MaterialLib { get; set; }

    public static global::Liberty.Rendering.Alchemy.AlchemyRenderer? Alchemy { get; set; }

    public static global::Liberty.Rendering.Alchemy.FxRuntime? FxRuntime { get; set; }

    public static global::Liberty.Rendering.Alchemy.FxEffectLibrary? FxEffectLibrary { get; set; }

    public static global::Liberty.Rendering.Meshes.VMeshLibrary? VMeshLibrary { get; set; }

    public static global::Liberty.Rendering.Meshes.RenderManager? Renderer { get; set; }

    public static global::Liberty.Rendering.Characters.DeformableComponent? Deform { get; set; }

    public static global::Liberty.Rendering.Materials.Appearance.FLAppearance? Appearance { get; set; }

    public static global::Liberty.Rendering.Meshes.VMeshWire? Wires { get; set; }

    public static global::System.Func<uint, string, bool>? CriticalWarningFn { get; set; }

    private static bool ReportCriticalWarning(uint id)
    {
        return CriticalWarningFn != null ? CriticalWarningFn(id, null!) : true;
    }

    private static bool SetConfiguration(string? iniFile)
    {
        if (iniFile != null)
        {
            return ProfileFile.OpenDacom(iniFile);
        }

        if (global::System.IO.File.Exists("DACOM.INI"))
        {
            return ProfileFile.OpenDacom("DACOM.INI");
        }

        string path = global::System.IO.Path.Combine(global::System.AppContext.BaseDirectory, "DACOM.INI");

        return ProfileFile.OpenDacom(path);
    }

    private static string ProfileLines(string name)
    {
        ProfileSection? section = ProfileFile.Dacom?.Section(name);
        return section != null ? string.Join("\n", section.Lines) : "";
    }

    private static bool StartSound(nint window)
    {
        bool started = true;

        if (Sound != null)
        {
            if (!Sound.Startup(window, SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE | SM_USE_RIGHT_HANDED_SYSTEM | SM_USE_3D_SOFTWARE_LIGHT))
            {
                started = false;
                Sound.Shutdown();
                Sound = null;
            }
        }

        StreamerStarted = Streamer.Init(0.0f);
        if (!StreamerStarted)
        {
            started = false;
        }

        return started;
    }

    public static bool Startup(nint window, string? iniFile)
    {
        if (!SetConfiguration(iniFile))
        {
            global::System.Diagnostics.Debug.Write("ERROR: creating DACOM with INI file\n");
            return false;
        }

        EngineHost.Start(window == 0);

        bool result = true;

        if (window != 0)
        {
            Pipeline = new global::Liberty.Graphics.RenderPipeline();
            RenderHost.Start(Pipeline, () => TextureLib);
            VMeshLibrary = RenderHost.Meshes;
            Sound = new ClientSoundManager();
            TextureLib = new global::Liberty.Graphics.Textures.TextureLibrary(ProfileLines("TextureLibrary"), ProfileLines("TextureFormatMaps"), Pipeline);
            MatAnimLibrary = RenderHost.Animations;
            MaterialBatcher = RenderHost.Batcher;
            MaterialLib = MaterialBatcher;
            Alchemy = AlchemyEntryPoints.Create(() => TextureLib);
            FxRuntime = Alchemy.Runtime;

            if (!StartSound(window))
            {
                result = ReportCriticalWarning(DALIB_WARNING_SOUND_INIT_FAILED);
            }
        }

        SceneEngine engine = new();
        EngineHost.Engine ??= engine;
        engine.AddComponent("Animation", new AnimationComponent());
        engine.AddComponent("Hardpoint", new Hardpoints());
        engine.AddComponent("Deformable", new DeformableComponent(ProfileFile.Dacom?.Section("Deformable")) { Graphics = new DeformableGraphics() });
        engine.AddComponent("RenderManager", new RenderManagerComponent(RenderHost.Renderer));
        engine.AddComponent("FLAppearance", new FLAppearanceComponent(RenderHost.Appearance));
        engine.AddComponent("VMeshWire", new VMeshWireComponent(RenderHost.Wires));

        DALib.Start(engine);
        Renderer = engine.GetComponent<RenderManagerComponent>()?.Renderer;
        Deform = engine.GetComponent<DeformableComponent>();
        Appearance = engine.GetComponent<FLAppearanceComponent>()?.Appearance;
        Wires = engine.GetComponent<VMeshWireComponent>()?.Wires;

        FxEffectLibrary = Alchemy?.Runtime.EffectLibrary;

        return result;
    }

    public static void Shutdown(nint window)
    {
        global::System.Diagnostics.Debug.Write("DALib::Shutdown () ENTER\n");

        if (FxEffectLibrary != null)
        {
            FxEffectLibrary.Shutdown();
        }

        FxEffectLibrary = null;

        Renderer = null;
        Deform = null;
        Appearance = null;
        Wires = null;
        if (ReferenceEquals(EngineHost.Engine, DALib.Engine))
        {
            EngineHost.Engine = null;
        }
        DALib.Stop();

        VMeshLibrary = null;
        MatAnimLibrary = null;
        TextureLib = null;
        MaterialBatcher = null;
        MaterialLib = null;

        if (Alchemy != null)
        {
            Alchemy.Nodes.ClearNodes();
            Alchemy.ReleaseVertexBuffer();
            Alchemy = null;
        }

        FxRuntime = null;

        if (Pipeline != null)
        {
            Pipeline.CleanupVertexBuffers();
        }

        if (StreamerStarted)
        {
            Streamer.Shutdown();
            StreamerStarted = false;
        }

        if (Sound != null)
        {
            Sound.Shutdown();
            Sound = null;
        }

        if (Pipeline != null)
        {
            Pipeline.Shutdown();
            Pipeline = null;
        }

        EngineHost.Stop();

        global::System.Diagnostics.Debug.Write("DALib::Shutdown () EXIT\n");
    }
}
