using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class UIPage
{
    public class ControlDescription
    {
        public string? Type;

        public object? Parameters;

        public string? Name;

        public float X;

        public float Y;
    }

    public class PageDescription
    {
        public UIPage.ControlDescription?[]? Controls;

        public void Zero()
        {
            Controls = null;
        }
    }

    public class SizeParameters
    {
        public float Width;

        public float Height;
    }

    public class TextParameters : UIPage.SizeParameters
    {
        public string? Text;
    }

    public class TextMessageButtonParameters : UIPage.TextParameters
    {
        public int Message;

        public uint Ids;

        public string? Model;
    }

    public class WindowObjectParameters : UIPage.SizeParameters
    {
        public string? File;

        public float Distance;
    }

    public class TableParameters : UIPage.SizeParameters
    {
        public uint Rows;

        public uint Columns;
    }

    public class ScrollParameters : UIPage.SizeParameters
    {
        public float First;

        public float Last;

        public float Page;

        public float Step;

        public bool Horizontal;
    }

    public class PageLoader
    {
        public void Clear()
        {
            Controls.Clear();
            Page.Zero();
        }

        public List<UIPage.ControlDescription?> Controls = [];

        public UIPage.PageDescription Page = new();

        public PageLoader()
        {
            Page.Zero();
        }

        protected virtual void Destruct()
        {
            Clear();
        }

        public void Delete() => Destruct();

        public bool Load(string? filename)
        {
            bool result = false;

            Clear();

            string content = "";
            if (DataFiles.Read(filename, ref content))
            {
                string type = "";
                string name = "";
                string text = "";
                string model = "";
                float controlX = 0.0f, controlY = 0.0f, width = 0.0f, height = 0.0f;

                result = true;
                foreach (string line in DataFiles.ReadTextLines(content, 256))
                {
                    if (line.Length == 0 || line[0] == '#' || LineReader.IsSpace(line[0]))
                        continue;
                    if (new LineReader(line).Word(ref type).Count != 1)
                        continue;

                    text = "";

                    if (string.CompareOrdinal(type, "UIStaticText") == 0 || string.CompareOrdinal(type, "UITextEdit") == 0)
                    {
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref controlX).Number(ref controlY).Number(ref width)
                            .Number(ref height).Quote().Quoted(ref text).Count;
                        if (count != 6 && count != 7)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TextParameters textParameters = AddControl<UIPage.TextParameters>(Controls, type, name, controlX, controlY, width,
                            height);
                        textParameters.Text = CopyWideString(text);
                    }
                    else if (string.CompareOrdinal(type, "UITextMsgButton") == 0)
                    {
                        float message = 0.0f;
                        model = "";
                        int ids = 0;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref controlX).Number(ref controlY).Number(ref width)
                            .Number(ref height).Quote().Quoted(ref text).Quote().Number(ref message).Quote().Quoted(ref model).Quote()
                            .Integer(ref ids).Count;
                        if (count < 7 || count > 10)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TextMessageButtonParameters buttonParameters = AddControl<UIPage.TextMessageButtonParameters>(Controls, type, name,
                            controlX, controlY, width, height);
                        buttonParameters.Text = CopyWideString(text);
                        buttonParameters.Message = FloatToInt(message);
                        buttonParameters.Ids = (uint)ids;
                        if (string.CompareOrdinal(model, NoModel) == 0)
                            buttonParameters.Model = null;
                        else if (model.Length != 0 && string.CompareOrdinal(model, DefaultModel) != 0)
                            buttonParameters.Model = model;
                        else
                            buttonParameters.Model = DefaultModel;
                    }
                    else if (string.CompareOrdinal(type, "UIListBox") == 0 || string.CompareOrdinal(type, "UIWinDeform") == 0 ||
                        string.CompareOrdinal(type, "UIRichTextWin") == 0 || string.CompareOrdinal(type, "UIShipViewControl") == 0)
                    {
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref controlX).Number(ref controlY).Number(ref width)
                            .Number(ref height).Count;
                        if (count != 6)
                        {
                            result = false;
                            break;
                        }

                        AddControl<UIPage.SizeParameters>(Controls, type, name, controlX, controlY, width, height);
                    }
                    else if (string.CompareOrdinal(type, "UIWinObject") == 0)
                    {
                        float distance = 0.0f;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref controlX).Number(ref controlY).Number(ref width)
                            .Number(ref height).Number(ref distance).Word(ref text).Count;
                        if (count != 8)
                        {
                            result = false;
                            break;
                        }

                        UIPage.WindowObjectParameters objectParameters = AddControl<UIPage.WindowObjectParameters>(Controls, type, name, controlX, controlY,
                            width, height);
                        objectParameters.File = text;
                        objectParameters.Distance = distance;
                    }
                    else if (string.CompareOrdinal(type, "UIFastTable") == 0)
                    {
                        float rows = 0.0f, columns = 0.0f;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref controlX).Number(ref controlY).Number(ref width)
                            .Number(ref height).Number(ref rows).Number(ref columns).Count;
                        if (count != 8)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TableParameters tableParameters = AddControl<UIPage.TableParameters>(Controls, type, name, controlX, controlY, width,
                            height);
                        tableParameters.Columns = (uint)FloatToLong(columns);
                        tableParameters.Rows = (uint)FloatToLong(rows);
                    }
                    else if (string.CompareOrdinal(type, "UIScroll") == 0 || string.CompareOrdinal(type, "UICycle") == 0)
                    {
                        float first = 0.0f, last = 0.0f, pageSize = 0.0f, step = 0.0f;
                        int horizontal = 0;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref controlX).Number(ref controlY).Number(ref width)
                            .Number(ref height).Number(ref first).Number(ref last).Number(ref pageSize).Number(ref step)
                            .Integer(ref horizontal).Count;
                        if (count != 10 && count != 11)
                        {
                            result = false;
                            break;
                        }

                        UIPage.ScrollParameters scrollParameters = AddControl<UIPage.ScrollParameters>(Controls, type, name, controlX, controlY, width,
                            height);
                        scrollParameters.First = first;
                        scrollParameters.Last = last;
                        scrollParameters.Page = pageSize;
                        scrollParameters.Step = step;
                        scrollParameters.Horizontal = horizontal != 0;
                    }
                    else
                    {
                        result = false;
                        break;
                    }
                }

                if (result)
                {
                    Page.Controls = new UIPage.ControlDescription?[Controls.Count + 1];

                    int control = 0;
                    foreach (UIPage.ControlDescription? controlDescription in Controls)
                        Page.Controls[control++] = controlDescription;
                    Page.Controls[control] = null;
                }
            }

            return result;
        }

        private sealed class LineReader(string line)
        {
            private int _position;
            private bool _failed;

            public int Count { get; private set; }

            public static bool IsSpace(char character) => character == ' ' || character is >= '\t' and <= '\r';

            public LineReader Word(ref string word)
            {
                if (_failed)
                    return this;
                SkipSpace();
                int start = _position;
                while (_position < line.Length && !IsSpace(line[_position]))
                    _position++;
                return Read(start, ref word, line[start.._position]);
            }

            public LineReader Number(ref float value)
            {
                if (_failed)
                    return this;
                SkipSpace();
                int start = _position;
                _position = NumberEnd(start, fraction: true);
                if (_position == start)
                    return Read(start, ref value, 0.0f);
                return Read(start, ref value, (float)double.Parse(line.AsSpan(start, _position - start), NumberStyles.Float,
                    CultureInfo.InvariantCulture));
            }

            public LineReader Integer(ref int value)
            {
                if (_failed)
                    return this;
                SkipSpace();
                int start = _position;
                _position = NumberEnd(start, fraction: false);
                return Read(start, ref value, LeadingNumber.Integer(line[start.._position]));
            }

            public LineReader Quote()
            {
                if (_failed)
                    return this;
                SkipSpace();
                if (_position < line.Length && line[_position] == '"')
                    _position++;
                else
                    _failed = true;
                return this;
            }

            public LineReader Quoted(ref string text)
            {
                if (_failed)
                    return this;
                int start = _position;
                int quote = line.IndexOf('"', _position);
                _position = quote >= 0 ? quote : line.Length;
                return Read(start, ref text, line[start.._position]);
            }

            private LineReader Read<T>(int start, ref T target, T value)
            {
                if (_position == start)
                {
                    _failed = true;
                    return this;
                }
                target = value;
                Count++;
                return this;
            }

            private void SkipSpace()
            {
                while (_position < line.Length && IsSpace(line[_position]))
                    _position++;
            }

            private int NumberEnd(int start, bool fraction)
            {
                int index = start;
                if (index < line.Length && line[index] is '+' or '-')
                    index++;
                int digits = 0;
                while (index < line.Length && char.IsAsciiDigit(line[index]))
                {
                    index++;
                    digits++;
                }
                if (fraction && index < line.Length && line[index] == '.')
                {
                    index++;
                    while (index < line.Length && char.IsAsciiDigit(line[index]))
                    {
                        index++;
                        digits++;
                    }
                }
                if (digits == 0)
                    return start;
                if (fraction && index < line.Length && line[index] is 'e' or 'E')
                {
                    int exponent = index + 1;
                    if (exponent < line.Length && line[exponent] is '+' or '-')
                        exponent++;
                    if (exponent < line.Length && char.IsAsciiDigit(line[exponent]))
                    {
                        index = exponent;
                        while (index < line.Length && char.IsAsciiDigit(line[index]))
                            index++;
                    }
                }
                return index;
            }
        }

        public UIPage.PageDescription? GetPage()
        {
            return Page;
        }
    }

    public interface IUIPage
    {
        Window3D? Find(string? name);
    }

    public class MasterWindow : Window3D, UIPage.IUIPage, Event.IHandler
    {
        public virtual bool Handle(int @event)
        {
            return false;
        }

        public UIPage.PageDescription? Description;

        public UIPage.IUIPage? Page;

        public MasterWindow(UIPage.PageDescription? pageDescription)
        {
            this.Description = pageDescription;
            Page = null;
        }

        protected override void Destruct()
        {
            (Page as UIPage.Page)?.Delete();
            Page = null;
            Event.IHandler.Destruct(this);
            base.Destruct();
        }

        public virtual Window3D? Find(string? name)
        {
            return Page != null ? Page.Find(name) : null;
        }

        public override bool Setup(Window3D? parent, object? argument)
        {
            base.Setup(parent, argument);

            if (Description == null)
                return false;

            global::Liberty.Engine.Cameras.IRenderCamera? camera = WindowManager.GetCamera();
            Vector topLeft = default;
            camera!.ScreenToPoint(ref topLeft, 0.0f, 0.0f);
            Vector bottomRight = default;
            camera.ScreenToPoint(ref bottomRight, (float)DisplayManager.ScreenWidth, (float)DisplayManager.ScreenHeight);

            float height = topLeft.Y - bottomRight.Y;
            Transform pageTransform = new Transform(new Matrix3(height, 0.0f, 0.0f, 0.0f, height, 0.0f, 0.0f, 0.0f, 1.0f),
                new Vector(0.0f, 0.0f, 0.0f));
            pageTransform.Translation = new Vector(0.0f, 0.0f, PageDepthOffset + topLeft.Z);
            Page = CreatePage(Description, pageTransform, this);
            return Page != null;
        }

        public override void OnClose()
        {
            (Page as UIPage.Page)?.Delete();
            Page = null;
            base.OnClose();
        }
    }

    public class WindowReference<T>
    {
        public WindowReference()
        {
            Window = default;
        }

        public void CopyFrom(Window3D? window)
        {
            Window = (T?)(object?)window;
        }

        public T? Window;
    }

    internal static string?[] s_censusPages =
    {
        "Interface\\intro\\PAGE_ServerSelect.page",
        "Interface\\intro\\PAGE_AccountSelect.page",
        "Interface\\intro\\PAGE_CharacterSelect.page",
        "Interface\\intro\\PAGE_CharSelectSingle.page",
        "Interface\\intro\\PAGE_CharacterCreate.page",
    };

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.page");
        foreach (string? file in s_censusPages)
        {
            UIPage.PageLoader loader = new UIPage.PageLoader();
            bool loaded = loader.Load(file);
            using CensusScope scope = new CensusScope(census, $"page {file}");
            census.Flag("loaded", loaded);
            int index = 0;
            foreach (UIPage.ControlDescription? control in loader.Controls)
            {
                using CensusScope element = new CensusScope(census, $"control[{index++}]");
                census.Text("type", control!.Type);
                census.Text("name", control.Name);
                census.Real("x", control.X);
                census.Real("y", control.Y);

                UIPage.SizeParameters size = (UIPage.SizeParameters)control.Parameters!;
                census.Real("params.width", size.Width);
                census.Real("params.height", size.Height);
                string? type = control.Type;
                if (string.CompareOrdinal(type, "UIStaticText") == 0 || string.CompareOrdinal(type, "UITextEdit") == 0 || string.CompareOrdinal(type, "UITextMsgButton") == 0)
                {
                    UIPage.TextParameters text = (UIPage.TextParameters)control.Parameters!;
                    census.Wide("params.text", text.Text);
                }
                if (string.CompareOrdinal(type, "UITextMsgButton") == 0)
                {
                    UIPage.TextMessageButtonParameters button = (UIPage.TextMessageButtonParameters)control.Parameters!;
                    census.Integer("params.message", button.Message);
                    census.Integer("params.ids", button.Ids);
                    census.Text("params.model", button.Model);
                }
                else if (string.CompareOrdinal(type, "UIWinObject") == 0)
                {
                    UIPage.WindowObjectParameters windowObject = (UIPage.WindowObjectParameters)control.Parameters!;
                    census.Text("params.file", windowObject.File);
                    census.Real("params.distance", windowObject.Distance);
                }
                else if (string.CompareOrdinal(type, "UIFastTable") == 0)
                {
                    UIPage.TableParameters table = (UIPage.TableParameters)control.Parameters!;
                    census.Integer("params.rows", table.Rows);
                    census.Integer("params.columns", table.Columns);
                }
                else if (string.CompareOrdinal(type, "UIScroll") == 0 || string.CompareOrdinal(type, "UICycle") == 0)
                {
                    UIPage.ScrollParameters scroll = (UIPage.ScrollParameters)control.Parameters!;
                    census.Real("params.first", scroll.First);
                    census.Real("params.last", scroll.Last);
                    census.Real("params.page", scroll.Page);
                    census.Real("params.step", scroll.Step);
                    census.Flag("params.horizontal", scroll.Horizontal);
                }
            }
            census.Integer("control.count", index);
        }
    }

    internal const float PageDepthOffset = -1e-8f;

    internal const string DefaultModel = "<default>";

    internal const string NoModel = "<none>";

    public class Page : UIPage.IUIPage
    {
        protected virtual void Destruct()
        {
            Clear();
        }

        public void Delete() => Destruct();

        public virtual Window3D? Find(string? name)
        {
            return _windows.TryGetValue(name!, out Window3D? window) ? window : null;
        }

        public bool Initialize(UIPage.PageDescription? pageDescription, in Transform pageTransform, Window3D? parent)
        {
            Clear();
            return Create(pageDescription.Controls, parent, pageTransform);
        }

        private void Clear()
        {
            foreach (Window3D? window in _windows.Values)
                window?.Delete();
            _windows.Clear();
        }

        private bool Create(UIPage.ControlDescription?[]? descriptions, Window3D? parent, in Transform pageTransform)
        {
            if (descriptions == null)
                return true;

            for (int controlIndex = 0; descriptions[controlIndex] != null; controlIndex++)
            {
                UIPage.ControlDescription controlDescription = descriptions[controlIndex]!;
                Window3D? window = WindowManager.CreateWindow(controlDescription.Name, controlDescription.Type, parent,
                    controlDescription.Parameters);
                if (window == null)
                    return false;

                Transform place = Transform.Identity;
                place.Translation = new Vector(controlDescription.X, controlDescription.Y, 0.0f);
                window.Place(pageTransform * place);
                _windows[controlDescription.Name!] = window;
            }
            return true;
        }

        private SortedDictionary<string, Window3D?> _windows = new(StringComparer.Ordinal);
    }

    internal static UIPage.IUIPage? CreatePage(UIPage.PageDescription? pageDescription, in Transform pageTransform, Window3D? parent)
    {
        Page page = new Page();
        if (!page.Initialize(pageDescription, pageTransform, parent))
        {
            page.Delete();
            return null;
        }
        return page;
    }

    internal static string? CopyWideString(string? text)
    {
        int length = text!.Length;
        char[] copy = new char[length];
        for (int characterIndex = 0; characterIndex < length; characterIndex++)
            copy[characterIndex] = (char)(sbyte)text[characterIndex];
        return new string(copy);
    }

    internal static TParameters AddControl<TParameters>(List<UIPage.ControlDescription?> controls, string? type,
        string? name, float controlX, float controlY, float width, float height) where TParameters : UIPage.SizeParameters, new()
    {
        UIPage.ControlDescription controlDescription = new UIPage.ControlDescription();
        controlDescription.X = controlX;
        controlDescription.Y = controlY;
        controlDescription.Type = type;
        controlDescription.Name = name;

        TParameters parameters = new TParameters();
        controlDescription.Parameters = parameters;
        parameters.Width = width;
        parameters.Height = height;
        controls.Add(controlDescription);
        return parameters;
    }
}
