using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Liberty.Files;
using Liberty.Files.Text;
using Liberty.Files.Utf;
using Liberty.Graphics.Textures;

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
            Log.Warning($"ShapeMap: unable to find shape '{name}'");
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

    public static readonly ShapeMap Effects = new();

    internal static TextureObject FindTexture(string name)
    {
        using TextureLease lease = LibraryTexture.Acquire(name);
        if (lease == TextureLease.None)
        {
            Log.Warning($"''\n\nmissing texture ({name})");
        }
        return lease.Texture;
    }

    internal static bool OpenFile(IniFileReader ini, string file) => ini.Open(DataFolder.Path(file));

    public void Unload()
    {
        foreach (Shape shape in _shapes.Values)
        {
            shape.Release();
        }
        Clear();
    }

    public void Load(string file)
    {
        IniFileReader ini = new();
        List<TextureSet> libraries = [];

        uint oldLodMin = RenderHost.Textures.LodLoadMin;
        RenderHost.Textures.LodLoadMin = 0;

        if (OpenFile(ini, file))
        {
            string lastTextureFile = "";
            TextureObject texture = TextureObject.None;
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
                            texture = TextureObject.None;
                            textureHasShapes = true;
                            dimShape = null;

                            string name = ini.GetValueString(0);
                            if (name.Length != 0 && !string.Equals(lastTextureFile, name, StringComparison.OrdinalIgnoreCase))
                            {
                                lastTextureFile = name;

                                using UtfArchive? textureFile = DataFolder.OpenArchive(lastTextureFile);
                                if (textureFile != null)
                                {
                                    libraries.Add(RenderHost.Textures.LoadLibrary(textureFile.Root));
                                }
                                else
                                {
                                    Log.Error($"\nfile not found ({lastTextureFile})");
                                }
                            }
                        }
                        else if (ini.IsValue("name") || ini.IsValue("texture_name"))
                        {
                            if (!textureHasShapes)
                            {
                                Log.Error("\nshape definition never followed texture");
                            }

                            dimShape = null;
                            textureHasShapes = false;
                            string name = ini.GetValueString(0);
                            texture = FindTexture(name);
                        }
                        else if (ini.IsValue("shape_name"))
                        {
                            textureHasShapes = true;
                            if (texture == TextureObject.None)
                            {
                                Log.Error("\n'shape_name' field must be preceeded by valid 'texture_name' field");
                                continue;
                            }

                            string name = ini.GetValueString(0);
                            Shape found = this[name];
                            if (found.Texture == TextureObject.None)
                            {
                                found.SetTexture(texture);
                                dimShape = found;
                            }
                            else
                            {
                                dimShape = null;
                                Log.Error($"\nshape name ({name}) already found");
                            }
                        }
                        else if (ini.IsValue("tex_shape"))
                        {
                            dimShape = null;
                            texture = TextureObject.None;
                            if (!textureHasShapes)
                            {
                                Log.Error("\nshape definition never followed texture");
                            }

                            string name = ini.GetValueString(0);
                            TextureObject loaded = FindTexture(name);
                            if (loaded != TextureObject.None)
                            {
                                Shape found = this[name];
                                if (found.Texture == TextureObject.None)
                                {
                                    found.SetTexture(loaded);
                                }
                                else
                                {
                                    Log.Error($"\nshape name ({name}) already found");
                                }
                            }
                        }
                        else if (ini.IsValue("dim"))
                        {
                            if (texture == TextureObject.None)
                            {
                                Log.Error("\n'dim' field must be preceeded by 'texture_name' field");
                            }
                            else if (dimShape == null)
                            {
                                Log.Error("\n'dim' field must be preceeded by 'shape_name' field");
                            }
                            else
                            {
                                float Value(uint valueIndex) => (float)(!ini.IsValueEmpty(valueIndex) ? ini.GetValueNumber(valueIndex) : -1.0);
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
                            Log.Warning($"{text}");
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
                            Log.Warning("\nunknown shape parameter");
                        }
                    }

                    if (name.Length == 0)
                    {
                        Log.Error("\nno shape name was specified");
                    }
                    else if (texture == TextureObject.None)
                    {
                        Log.Error("bad texture id");
                    }
                    else
                    {
                        Shape found = this[name];
                        if (found.Texture != TextureObject.None)
                        {
                            Log.Error($"\nshape name ({name}) already found");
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
            Log.Error($"unable to load shape file '{file}'");
        }

        foreach (TextureSet library in libraries)
        {
            library.Dispose();
        }
        RenderHost.Textures.LodLoadMin = oldLodMin;
    }
}
