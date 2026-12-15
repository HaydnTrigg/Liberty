using System;
using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class ButtonIcons
{
    public static bool Draw(ButtonIcon? icon, in Vector position, in Rgba color, float size, int orientation, float angle)
    {
        if (icon == null || icon.Shape == null)
        {
            return false;
        }

        RenderHost.Textures.GetFrame(icon.Shape.Texture, 0, out global::Liberty.Graphics.Textures.TextureFrame frame);
        QuadImage image = QuadImage.FromFrame(frame);

        float left = icon.TextureU + Edge;
        float top = icon.TextureV + Edge;
        float right = icon.Size + icon.TextureU - Edge;
        float bottom = icon.Size + icon.TextureV - Edge;
        switch (orientation)
        {
            case 0:
                image.Uv = new QuadRect { X0 = left, Y0 = top, X1 = right, Y1 = bottom };
                break;
            case 1:
                image.Uv = new QuadRect { X0 = right, Y0 = top, X1 = left, Y1 = bottom };
                break;
            case 2:
                image.Uv = new QuadRect { X0 = left, Y0 = bottom, X1 = right, Y1 = top };
                break;
            case 3:
                image.Uv = new QuadRect { X0 = right, Y0 = bottom, X1 = left, Y1 = top };
                break;
        }

        QuadCache.SetGroup(s_quadGroup);
        QuadCache.GetBatch(image, QuadBlend.Alpha, true);
        QuadCache.AddBillboard(WindowManager.Camera, position, Rgba.ToArgb(color), size, angle);
        return true;
    }

    public static void Load()
    {
        if (!s_loaded)
        {
            Read();
        }
    }

    public static void Flush()
    {
        using global::Liberty.Graphics.ScopedRenderState zFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.Always);
        using global::Liberty.Graphics.ScopedRenderState zWrite = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
        QuadCache.Flush(RenderHost.Pipeline, s_quadGroup);
    }

    public static void Unload()
    {
        s_icons.Clear();
        s_shapes.Unload();
    }

    public static void WriteCensus(CensusWriter census)
    {
        Load();
        census.Section("client.button");
        ClientCensus.WriteShapeMap(census, "button.shape", s_shapes);
        for (int iconIndex = 0; iconIndex < s_icons.Count; iconIndex++)
        {
            ButtonIcon icon = s_icons[iconIndex];
            using CensusScope scope = new(census, $"button.icon[{(uint)iconIndex}]");
            census.Text("name", icon.Name);
            census.Real("u", icon.TextureU);
            census.Real("v", icon.TextureV);
            census.Real("size", icon.Size);

            string? shape = null;
            foreach ((string name, Shape candidate) in s_shapes)
            {
                if (candidate == icon.Shape)
                {
                    shape = name;
                }
            }
            census.Text("shape", shape);
            census.Real("scale", icon.Scale);
        }
        using CensusScope countScope = new(census, "button.icon");
        census.Integer("count", s_icons.Count);
    }

    internal static List<ButtonIcon> s_icons = [];

    internal static ShapeMap s_shapes = new();

    internal static QuadGroup s_quadGroup = new("buttons");

    internal static bool s_loaded = false;

    internal const float Edge = (float)(1.0f / 256.0f);

    internal static void Read()
    {
        s_loaded = true;

        s_shapes.Load("Interface\\ButtonTextures.ini", global::Liberty.Files.FileSystems.DataFolder.Files);
        Shape? montage32 = s_shapes.FindShape("Montage32");
        Shape? montage64 = s_shapes.FindShape("Montage64");
        Shape? targetingElements = s_shapes.FindShape("HUD_targetingelement");
        Shape? talkElements = s_shapes.FindShape("HUD_talkelement");

        string path = "";
        GamePaths.GetFileSystemPath(ref path, "interface\\ButtonMontage.ini", global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Montage"))
            {
                continue;
            }

            float textureU = 0.0f;
            float textureV = 0.0f;
            float step = 0.0f;
            int size = 0;
            int texture = 0;
            while (ini.ReadValue())
            {
                if (ini.IsValue("size"))
                {
                    size = ini.GetValueInt(0);
                    int count = size > 0 ? 256 / size : 4;
                    step = 1.0f / count;
                    textureU = 0.0f;
                    textureV = 0.0f;
                }
                else if (ini.IsValue("texture"))
                {
                    texture = ini.GetValueInt(0);
                }
                else if (ini.IsValue("num_pages"))
                {
                }
                else
                {
                    Shape? shape = null;
                    if (texture == 2)
                    {
                        shape = targetingElements;
                    }
                    else if (texture == 3)
                    {
                        shape = talkElements;
                        step = 0.5f;
                    }
                    else if (size == 32)
                    {
                        shape = montage32;
                    }
                    else if (size == 64)
                    {
                        shape = montage64;
                    }

                    float scale = 0.0f;
                    if (!ini.IsValueEmpty(1))
                    {
                        scale = (float)ini.GetValueNumber(1);
                    }
                    s_icons.Add(new ButtonIcon(ini.GetValueName(), textureU, textureV, step, shape, scale));

                    textureU += step;
                    if (textureU > 0.99f)
                    {
                        textureU = 0.0f;
                        textureV += step;
                        if (textureV > 0.99f)
                        {
                            textureV = 0.0f;
                        }
                    }
                }
            }
        }
    }

    public static ButtonIcon? Find(string? name)
    {
        Load();
        foreach (ButtonIcon icon in s_icons)
        {
            if (string.Equals(icon.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return icon;
            }
        }
        return null;
    }
}
