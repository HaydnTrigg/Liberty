
namespace Liberty.Client;
using static Liberty.Client.FLFxMesh_cpp;

public static partial class Globals
{
    public static bool FxMesh_CreateFactory(ref global::Liberty.Rendering.Alchemy.IFxMeshFactory? factory)
    {
        factory = new FLFxMeshFactory();
        return true;
    }
}

internal static partial class FLFxMesh_cpp
{
    public partial class FLFxMesh : ObjectHandle, global::Liberty.Rendering.Alchemy.IFxMesh
    {

        protected override void Destruct()
        {
            Destroy();
            base.Destruct();
        }

        public virtual Transform Transform
        {
            get => get_transform();
            set => set_transform(value);
        }

        public virtual void Update(float seconds)
        {
            DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, seconds);
        }

        public virtual void Render(global::Liberty.Engine.Cameras.IFxCamera camera)
        {
            using ScopedRenderState zwrite = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
            using ScopedRenderState zfunc = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction,
                global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            draw((global::Liberty.Engine.Cameras.IRenderCamera)camera, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum);
        }

        public virtual void Destroy()
        {
            MaterialLib_Release(ref model_materials);
            if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                DALib.Engine.DestroyInstance(instance);
                instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            }
        }
    }

    public partial class FLFxMeshFactory : global::Liberty.Rendering.Alchemy.IFxMeshFactory
    {

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public virtual global::Liberty.Rendering.Alchemy.IFxMesh? Create(int id, string? name, Vector position)
        {
            string file = Text.Fit(CFormat.Sprintf("fx\\misc\\%s.3db", name), 31);

            int archetype = default;
            if (!Archetype.Load(file, ref archetype, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Scene.Animation.ScriptSet?>()))
            {
                return null;
            }

            FLFxMesh fx = new FLFxMesh();
            fx.load_materials(file, null);
            fx.create(archetype);
            fx.set_position(position);
            DALib.Engine.ReleaseArchetype(archetype);
            return fx;
        }
    }
}
