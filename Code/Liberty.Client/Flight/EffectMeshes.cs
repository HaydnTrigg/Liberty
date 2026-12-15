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
            EngineHost.Engine.UpdateInstance(Instance, seconds);
        }

        public virtual void Render(global::Liberty.Engine.Cameras.IFxCamera camera)
        {
            using global::Liberty.Graphics.ScopedRenderState depthWrite = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
            using global::Liberty.Graphics.ScopedRenderState depthFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.LessEqual);
            DrawInstance((global::Liberty.Engine.Cameras.IRenderCamera)camera, skipCulling: true);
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
