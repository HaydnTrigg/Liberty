
namespace Liberty.Client.Ximage;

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

    protected global::Liberty.Graphics.RenderPipeline? render_pipeline;
    protected global::Liberty.Graphics.Textures.TextureLibrary? texture_library;
    protected uint[] textures = [];
    protected BIGIMAGEUV[] uvs = [];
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
