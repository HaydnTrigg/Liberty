using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Liberty.Files.Text;

namespace Liberty.Client.Common;

public class ShapeMap : IEnumerable<KeyValuePair<string, Shape>>
{
    private readonly SortedDictionary<string, Shape> _shapes = new(AsciiLowerCaseComparer.Instance);

    private string? _lastName;

    private Shape? _lastShape;

    public int Count => _shapes.Count;

    public Shape this[string name]
    {
        get
        {
            if (!_shapes.TryGetValue(name, out Shape? shape))
            {
                shape = new Shape();
                _shapes.Add(name, shape);
            }
            return shape;
        }
    }

    public Shape? Lookup(string? name)
    {
        if (_lastShape == null || !string.Equals(_lastName, name, StringComparison.OrdinalIgnoreCase))
        {
            _lastName = name;
            _lastShape = _shapes.GetValueOrDefault(name ?? "");
        }
        return _lastShape;
    }

    public Shape? FindShape(string? name)
    {
        Shape? shape = Lookup(name);
        if (shape == null)
        {
            GameLog.Warning($"ShapeMap: unable to find shape '{name}'");
        }
        return shape;
    }

    public void Clear()
    {
        foreach (Shape shape in _shapes.Values.Reverse())
        {
            shape.Delete();
        }
        _shapes.Clear();
        _lastShape = null;
    }

    public IEnumerator<KeyValuePair<string, Shape>> GetEnumerator() => _shapes.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public static ShapeMap Effects = new();

    internal static uint FindTexture(string? name)
    {
        uint id = 0;
        if (LibraryTexture.GetTextureId(name, ref id) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Warning($"''\n\nmissing texture ({name})");
        }
        else
        {
            RenderHost.Textures!.ReleaseTexture(id);
        }
        return id;
    }

    internal static bool OpenFile(IniFileReader ini, string? file, global::Liberty.Files.FileSystems.FileSystem? folder)
    {
        string path;
        if (folder != null)
        {
            path = Path.Join(folder.GetFileName(), file);
        }
        else
        {
            path = file;
        }
        return ini.Open(path);
    }

    public void Unload()
    {
        foreach (Shape shape in _shapes.Values)
        {
            shape.Release();
        }
        Clear();
    }

    public void Load(string? file, global::Liberty.Files.FileSystems.FileSystem? folder)
    {
        IniFileReader ini = new();
        List<uint> libraries = [];

        uint oldLodMin = 0;
        oldLodMin = RenderHost.Textures!.GetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin);
        RenderHost.Textures.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, 0);

        if (OpenFile(ini, file, folder))
        {
            string lastTextureFile = "";
            uint texture = 0;
            bool textureHasShapes = true;

            while (ini.ReadHeader())
            {
                Shape? dimShape = null;

                if (ini.IsHeader("Texture"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("file"))
                        {
                            texture = 0;
                            textureHasShapes = true;
                            dimShape = null;

                            string name = ini.GetValueString(0);
                            if (name.Length != 0 && !string.Equals(lastTextureFile, name, StringComparison.OrdinalIgnoreCase))
                            {
                                lastTextureFile = name;

                                global::Liberty.Files.FileSystems.FileSystem? textureFile = null;
                                try
                                {
                                    global::Liberty.Files.FileSystems.OpenDescription description = new(lastTextureFile);
                                    if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(description, out textureFile) == global::Liberty.Files.FileSystems.GeneralResult.Ok)
                                    {
                                        uint library;
                                        RenderHost.Textures.LoadLibrary(textureFile, out library);
                                        libraries.Add(library);
                                    }
                                    else
                                    {
                                        GameLog.Error($"\nfile not found ({lastTextureFile})");
                                    }
                                }
                                finally
                                {
                                    textureFile?.Release();
                                }
                            }
                        }
                        else if (ini.IsValue("name") || ini.IsValue("texture_name"))
                        {
                            if (!textureHasShapes)
                            {
                                GameLog.Error("\nshape definition never followed texture");
                            }

                            dimShape = null;
                            textureHasShapes = false;
                            string name = ini.GetValueString(0);
                            texture = FindTexture(name);
                        }
                        else if (ini.IsValue("shape_name"))
                        {
                            textureHasShapes = true;
                            if (texture == 0)
                            {
                                GameLog.Error("\n'shape_name' field must be preceeded by valid 'texture_name' field");
                                continue;
                            }

                            string name = ini.GetValueString(0);
                            Shape found = this[name!];
                            if (found.Texture == 0)
                            {
                                found.SetTexture(texture);
                                dimShape = found;
                            }
                            else
                            {
                                dimShape = null;
                                GameLog.Error($"\nshape name ({name}) already found");
                            }
                        }
                        else if (ini.IsValue("tex_shape"))
                        {
                            dimShape = null;
                            texture = 0;
                            if (!textureHasShapes)
                            {
                                GameLog.Error("\nshape definition never followed texture");
                            }

                            string? name = ini.GetValueString(0);
                            uint id = FindTexture(name);
                            if (id != 0)
                            {
                                Shape found = this[name!];
                                if (found.Texture == 0)
                                {
                                    found.SetTexture(id);
                                }
                                else
                                {
                                    GameLog.Error($"\nshape name ({name}) already found");
                                }
                            }
                        }
                        else if (ini.IsValue("dim"))
                        {
                            if (texture == 0)
                            {
                                GameLog.Error("\n'dim' field must be preceeded by 'texture_name' field");
                            }
                            else if (dimShape == null)
                            {
                                GameLog.Error("\n'dim' field must be preceeded by 'shape_name' field");
                            }
                            else
                            {
                                float Value(uint valueIndex)
                                {
                                    return (float)(!ini.IsValueEmpty(valueIndex) ? ini.GetValueNumber(valueIndex) : -1.0);
                                }
                                float lowerRightY = Value(7);
                                float lowerRightX = Value(6);
                                float upperLeftY = Value(5);
                                float upperLeftX = Value(4);
                                float height = (float)ini.GetValueNumber(3);
                                float width = (float)ini.GetValueNumber(2);
                                float y = (float)ini.GetValueNumber(1);
                                float x = (float)ini.GetValueNumber(0);
                                dimShape.SetRect(x, y, width, height, upperLeftX, upperLeftY, lowerRightX, lowerRightY);
                                dimShape = null;
                            }
                        }
                        else
                        {
                            string text = $"unknown [Shape] parameter {ini.GetValueName()}";
                            GameLog.Warning($"{text}");
                        }
                    }
                }
                else if (ini.IsHeader("Shape"))
                {
                    textureHasShapes = true;
                    string name = "";
                    float x = 0.0f;
                    float y = 0.0f;
                    float width = 0.0f;
                    float height = 0.0f;
                    float upperLeftX = -1.0f;
                    float upperLeftY = -1.0f;
                    float lowerRightX = -1.0f;
                    float lowerRightY = -1.0f;

                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("name") || ini.IsValue("shape_name"))
                        {
                            name = ini.GetValueString(0);
                        }
                        else if (ini.IsValue("x"))
                        {
                            x = (float)ini.GetValueNumber(0);
                        }
                        else if (ini.IsValue("y"))
                        {
                            y = (float)ini.GetValueNumber(0);
                        }
                        else if (ini.IsValue("w"))
                        {
                            width = (float)ini.GetValueNumber(0);
                        }
                        else if (ini.IsValue("h"))
                        {
                            height = (float)ini.GetValueNumber(0);
                        }
                        else if (ini.IsValue("upper_left"))
                        {
                            upperLeftX = (float)ini.GetValueNumber(0);
                            upperLeftY = (float)ini.GetValueNumber(1);
                        }
                        else if (ini.IsValue("lower_right"))
                        {
                            lowerRightX = (float)(ini.GetValueNumber(0) + 1.0);
                            lowerRightY = (float)(ini.GetValueNumber(1) + 1.0);
                        }
                        else if (ini.IsValue("dim"))
                        {
                            x = (float)ini.GetValueNumber(0);
                            y = (float)ini.GetValueNumber(1);
                            width = (float)ini.GetValueNumber(2);
                            height = (float)ini.GetValueNumber(3);
                            upperLeftX = (float)ini.GetValueNumber(4);
                            upperLeftY = (float)ini.GetValueNumber(5);
                            lowerRightX = (float)ini.GetValueNumber(6);
                            lowerRightY = (float)ini.GetValueNumber(7);
                        }
                        else
                        {
                            GameLog.Warning("\nunknown shape parameter");
                        }
                    }

                    if (name.Length == 0)
                    {
                        GameLog.Error("\nno shape name was specified");
                    }
                    else if (texture == 0)
                    {
                        GameLog.Error("bad texture id");
                    }
                    else
                    {
                        Shape found = this[name!];
                        if (found.Texture != 0)
                        {
                            GameLog.Error($"\nshape name ({name}) already found");
                        }
                        else
                        {
                            found.SetTexture(texture);
                            found.SetRect(x, y, width, height, upperLeftX, upperLeftY, lowerRightX, lowerRightY);
                        }
                    }
                }
            }
        }
        else
        {
            GameLog.Error($"unable to load shape file '{file}'");
        }

        foreach (uint library in libraries)
        {
            RenderHost.Textures.FreeLibrary(library);
        }
        RenderHost.Textures.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, oldLodMin);
    }
}
