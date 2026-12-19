using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Client.Flight;
using Liberty.Engine.Cameras;
using Liberty.Files;
using Liberty.Files.Text;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Rendering.Alchemy;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class AlchemyRoute
{
    public static readonly TestRoute Route = new() { Name = "alchemy", Start = Start, Update = null };
    internal const int Steps = 60;
    internal const float StepSeconds = (float)(1.0f / 30.0f);

    public class FixedCamera : IRenderCamera
    {
        public void Place(in Transform placement)
        {
            this.Transform = placement;
            Inverse = placement.Inverse();
        }

        public virtual ref readonly Vector GetPosition() => ref Transform.Translation;

        public virtual ref readonly Matrix3 GetOrientation() => ref Transform.Orientation;

        public virtual ViewPane? GetPane() => null;

        public virtual float GetFovx() => 70.0f;

        public virtual float GetFovy() => 55.0f;

        public virtual float GetZnear() => 1.0f;

        public virtual float GetZfar() => 100000.0f;

        public virtual float GetAspect() => 1.0f;

        public virtual float GetHorizontalProjectionConstant() => 1.0f;

        public virtual float GetVerticalProjectionConstant() => 1.0f;

        public virtual bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector) => false;

        public virtual float ScreenToPoint(ref Vector worldVector, float screenX, float screenY) => 0.0f;

        public virtual Visibility ObjectVisibility(in Vector viewPosition, float radius) => Visibility.FullyVisible;

        public virtual ref readonly Transform GetInverseTransform() => ref Inverse;

        public Transform Transform = Transform.Identity;
        public Transform Inverse = Transform.Identity;

        public virtual ViewPane Pane { get => GetPane() ?? default; }

        public virtual float FovX { get => GetFovx(); }

        public virtual float FovY { get => GetFovy(); }

        public virtual float ZNear { get => GetZnear(); }

        public virtual float ZFar { get => GetZfar(); }

        public virtual float Aspect { get => GetAspect(); }

        public virtual float HorizontalProjectionConstant { get => GetHorizontalProjectionConstant(); }

        public virtual float VerticalProjectionConstant { get => GetVerticalProjectionConstant(); }

        public virtual Vector Position { get => GetPosition(); }

        public virtual Matrix3 Orientation { get => GetOrientation(); }

        public virtual Transform InverseTransform { get => GetInverseTransform(); }
    }

    internal static void FindEffectFiles(string root, string folder, List<string> files)
    {
        string search = root + "\\" + folder;
        if (!Directory.Exists(search))
        {
            return;
        }
        foreach (string entry in Directory.EnumerateFileSystemEntries(search, "*"))
        {
            string name = Path.GetFileName(entry);
            if (name == "." || name == "..")
            {
                continue;
            }
            if (Directory.Exists(entry))
            {
                FindEffectFiles(root, folder + name + "\\", files);
            }
            else if (name.Length > 4 && name.EndsWith(".ale", StringComparison.OrdinalIgnoreCase))
            {
                files.Add(folder + name);
            }
        }
    }

    internal static bool Play(uint id, bool batched, in Transform placement, IRenderCamera camera)
    {
        AlchemyRenderer alchemy = RenderHost.Alchemy;
        FxNode? node = alchemy.CreateNode();
        FxEffect? effect = null;
        if ((effect = Require(alchemy.Runtime.EffectLibrary).Create(node, id)) == null)
        {
            node.Release();
            return false;
        }
        FxNode? root = alchemy.Root;
        alchemy.AddNode(root, node);

        effect.SetTransform(FxTransformSelector.Local, placement);
        for (int step = 0; step < Steps; step++)
        {
            effect.UpdateTransforms();
            effect.Update(StepSeconds);
        }

        alchemy.Batching = batched;
        RenderHost.Pipeline.BeginScene();
        if (alchemy.Begin())
        {
            effect.Draw(camera);
            alchemy.End();
        }
        RenderHost.Pipeline.EndScene();

        effect.RemoveEmitters();
        effect.Update(StepSeconds);
        effect.RemoveNodes();
        effect.Dispose();
        alchemy.RemoveNode(node);
        node.Release();
        return true;
    }

    internal static void Start()
    {
        long begin = Environment.TickCount64;
        string root = ClientConfig.Current.DataPath;
        List<string> files = [];
        FindEffectFiles(root, "", files);
        files.Sort(AsciiLowerCaseComparer.Instance);

        AlchemyRenderer alchemy = RenderHost.Alchemy;
        alchemy.Nodes.ClearNodes();
        FxEffectLibrary effects = Require(alchemy.Runtime.EffectLibrary);
        effects.Shutdown();
        uint unread = 0;
        foreach (string file in files)
        {
            using UtfArchive? archive = DataFolder.OpenArchive(file);
            if (archive == null)
            {
                unread++;
                continue;
            }
            alchemy.Nodes.Read(archive.Root);
            effects.Read(archive.Root);
        }
        List<uint> ids = [.. effects.Archetypes.Keys];

        IFxMeshFactory? meshes = null;
        EffectMeshes.CreateFactory(ref meshes);
        alchemy.Runtime.MeshFactory = meshes;
        FixedCamera camera = new FixedCamera();
        Transform cameraPlace = Transform.Identity;
        cameraPlace.Translation = new Vector(100.0f, -50.0f, 160.0f);
        camera.Place(cameraPlace);
        Transform placement = Transform.Identity;
        placement.Orientation.SetOrientation(10.0f, 20.0f, 30.0f);
        placement.Translation = new Vector(100.0f, -50.0f, 25.0f);
        uint played = 0;
        uint draws = 0;
        FxRandom.Reset();
        RenderHost.Pipeline.Trace = new DrawTrace();
        for (int effectIndex = 0; effectIndex < ids.Count; effectIndex++)
        {
            played += Play(ids[effectIndex], (effectIndex & 1) != 0, placement, camera) ? 1u : 0u;
        }
        draws += (uint)(RenderHost.Pipeline.Trace?.Lines.Count ?? 0);
        RenderHost.Pipeline.Trace = null;

        TestDriver.Report($"{files.Count} files ({unread} unread), {ids.Count} effects, {played} played, {draws} draws, {(Environment.TickCount64 - begin)} ms");
        if (unread != 0 || ids.Count == 0 || played != (uint)ids.Count)
        {
            TestDriver.Finish(false, unread != 0 ? "an .ale file was not read" : "an effect could not be made");
            return;
        }
        TestDriver.Finish(true, null);
    }
}
