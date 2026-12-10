
namespace Liberty.Client;

public static partial class ZItem
{
    public abstract partial class Zitem
    {

        public abstract void render(global::Liberty.Engine.Cameras.IRenderCamera? camera);

        public abstract int get_type();

        public float distance;
    }

    public partial class ZItemGameObject : ZItem.Zitem
    {
        public ZItemGameObject(float distance, GameObject? @object, ObjectLod lod)
        {
            this.@object = @object;
            this.lod = lod;
            this.distance = distance;
        }

        public override int get_type()
        {
            if (@object!.kind == (int)OBJDB_SHIP)
            {
                return 0;
            }
            return @object.kind == (int)OBJDB_SOLAR ? 1 : 2;
        }

        public override void render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            @object!.draw(camera, lod.Clone(), in global::System.Runtime.CompilerServices.Unsafe.NullRef<Transform>(), null);
        }

        public GameObject? @object;
        public ObjectLod lod = new();
    }

    public partial class ZItemList
    {
        public uint flags;
        public uint unknown04;
        public float farDistance;
    }
    public static ZItem.ZItemList zitemList = new();
}
