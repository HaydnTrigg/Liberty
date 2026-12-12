using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class EffectMeshes
{
    public static bool CreateFactory(ref global::Liberty.Rendering.Alchemy.IFxMeshFactory? factory)
    {
        factory = new Factory();
        return true;
    }

    public class Mesh : ObjectHandle, global::Liberty.Rendering.Alchemy.IFxMesh
    {
        protected override void Destruct()
        {
            Destroy();
            base.Destruct();
        }

        public virtual Transform Transform
        {
            get => GetTransform();
            set => SetTransform(value);
        }

        public virtual void Update(float seconds)
        {
            EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.None, seconds);
        }

        public virtual void Render(global::Liberty.Engine.Cameras.IFxCamera camera)
        {
            using ScopedRenderState depthWrite = new ScopedRenderState(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
            using ScopedRenderState depthFunction = new ScopedRenderState(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.ZFunction,
                global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            DrawInstance((global::Liberty.Engine.Cameras.IRenderCamera)camera, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum);
        }

        public virtual void Destroy()
        {
            ModelLibraryRegister.Release(ref ModelMaterials);
            if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                EngineHost.Engine.DestroyInstance(Instance);
                Instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            }
        }
    }

    public class Factory : global::Liberty.Rendering.Alchemy.IFxMeshFactory
    {
        public virtual global::Liberty.Rendering.Alchemy.IFxMesh? Create(string? name, Vector position)
        {
            string file = $"fx\\misc\\{name}.3db";
            file = file.Length > 31 ? file[..31] : file;

            int archetype = default;
            if (!Archetype.Load(file, ref archetype))
            {
                return null;
            }

            Mesh mesh = new Mesh();
            mesh.LoadMaterials(file, null);
            mesh.Create(archetype);
            mesh.SetPosition(position);
            EngineHost.Engine.ReleaseArchetype(archetype);
            return mesh;
        }
    }
}
