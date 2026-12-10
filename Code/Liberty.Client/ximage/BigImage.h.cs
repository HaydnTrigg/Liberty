
namespace Liberty.Client.Ximage;
using static Liberty.Client.Ximage.Globals;

public partial class BigImage : IBigImage2
{

    public partial struct Tile
    {
        public uint width;
        public uint height;
        public int offset;
        public bool full_width;
        public bool full_height;
    }

    protected global::Liberty.Game.Runtime.ComPtr<global::Liberty.Graphics.RenderPipeline> render_pipeline = new();
    protected global::Liberty.Game.Runtime.ComPtr<global::Liberty.Graphics.Textures.TextureLibrary> texture_library = new();
    protected StdVector<uint> textures = new();
    protected StdVector<BIGIMAGEUV> uvs = new();
    protected uint num_columns;
    protected uint num_rows;
    protected int width;
    protected int height;
    protected uint color;
    protected byte alpha;
    protected global::Liberty.Graphics.PixelFormat texture_format;
    protected BIGIMAGERENDERPROC? render_proc;
    protected uint square_only;
    protected uint max_width;
    protected uint max_height;
}
