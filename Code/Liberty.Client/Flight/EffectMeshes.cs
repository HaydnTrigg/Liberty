using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Alchemy;

namespace Liberty.Client.Flight;

public static class EffectMeshes
{
    public static bool CreateFactory(ref IFxMeshFactory? factory)
    {
        factory = new Factory();
        return true;
    }

    public class Mesh : ObjectHandle, IFxMesh
    {
        public override void Delete()
        {
            Destroy();
            base.Delete();
        }

        public virtual Transform Transform
        {
            get => GetTransform();
            set => SetTransform(value);
        }

        public virtual void Update(float seconds) => Instance?.UpdateJoints();

        public virtual void Render(IFxCamera camera)
        {
            using ScopedState<bool> depthWrite = new(ref RenderHost.Pipeline.States.ZWriteEnable, false);
            using ScopedState<CompareFunction> depthFunction = new(ref RenderHost.Pipeline.States.ZFunction, CompareFunction.LessEqual);
            DrawInstance((IRenderCamera)camera, skipCulling: true);
        }

        public virtual void Destroy()
        {
            ModelLibraryRegister.Release(ref ModelMaterials);
            if (Instance != null)
            {
                Instance?.Destroy();
                Instance = null;
            }
        }
    }

    public class Factory : IFxMeshFactory
    {
        public virtual IFxMesh? Create(string? name, Vector position)
        {
            string file = $"fx\\misc\\{name}.3db";
            file = file.Length > 31 ? file[..31] : file;

            if (!Archetype.Load(file, out ArchetypeLease? archetype))
            {
                return null;
            }

            Mesh mesh = new Mesh();
            mesh.LoadMaterials(file, null);
            mesh.Create(archetype?.Archetype);
            mesh.SetPosition(position);
            archetype?.Dispose();
            return mesh;
        }
    }
}
