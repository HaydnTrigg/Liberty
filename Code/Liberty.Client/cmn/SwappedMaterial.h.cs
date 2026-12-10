
namespace Liberty.Client;

public partial class SwappedMaterial
{
    public string? get_material()
    {
        return material;
    }

    private void release_textures()
    {
        if (texture_id != 0)
        {
            ClientDALib.TextureLib!.ReleaseTexture(texture_id);
            texture_id = 0;
        }
        if (swap_id != 0)
        {
            ClientDALib.TextureLib!.ReleaseTexture(swap_id);
            swap_id = 0;
        }
    }

    private void restore()
    {
        if (swapped)
        {
            set_texture(texture);
            release_textures();
            swapped = false;
        }
    }

    private string? material;
    private string? texture;
    private uint texture_id;
    private uint swap_id;
    private bool swapped;
}
