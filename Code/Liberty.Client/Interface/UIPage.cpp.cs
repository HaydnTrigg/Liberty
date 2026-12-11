
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Liberty.Client;
using static Liberty.Client.UIPage_cpp;

public static partial class UIPage
{
    public partial class MasterWin
    {
        public MasterWin(UIPage.PageDesc? desc)
        {
            this.desc = desc;
            page = null;
        }

        protected override void Destruct()
        {
            (page as Page)?.Delete();
            page = null;
            Event.Handler.Destruct(this);
            base.Destruct();
        }

        public virtual Win3D? find(string? name)
        {
            return page != null ? page.find(name) : null;
        }

        public override bool setup(Win3D? parent, object? param)
        {
            base.setup(parent, param);

            if (desc == null)
                return false;

            global::Liberty.Engine.Cameras.IRenderCamera? camera = Win3D_GetCamera();
            Vector topLeft = default;
            camera!.ScreenToPoint(ref topLeft, 0.0f, 0.0f);
            Vector bottomRight = default;
            camera.ScreenToPoint(ref bottomRight, (float)screenWidth, (float)screenHeight);

            float height = topLeft.Y - bottomRight.Y;
            Transform transform = new Transform(new Matrix3(height, 0.0f, 0.0f, 0.0f, height, 0.0f, 0.0f, 0.0f, 1.0f),
                new Vector(0.0f, 0.0f, 0.0f));
            transform.Translation = new Vector(0.0f, 0.0f, PAGE_DEPTH_OFFSET + topLeft.Z);
            page = CreatePage(desc, transform, this);
            return page != null;
        }

        public override void on_close()
        {
            (page as Page)?.Delete();
            page = null;
            base.on_close();
        }
    }
}

public static partial class UIPage
{
    public partial class PageLoader
    {
        public PageLoader()
        {
            page.Zero();
        }

        protected virtual void Destruct()
        {
            clear();
        }

        public void Delete() => Destruct();

        public bool load(string? filename)
        {
            bool result = false;

            clear();

            string content = "";
            if (ReadDataFile(filename, ref content))
            {
                string type = "";
                string name = "";
                string text = "";
                string model = "";
                float x = 0.0f, y = 0.0f, width = 0.0f, height = 0.0f;

                result = true;
                foreach (string line in ReadTextLines(content, 256))
                {
                    if (line.Length == 0 || line[0] == '#' || LineReader.IsSpace(line[0]))
                        continue;
                    if (new LineReader(line).Word(ref type).Count != 1)
                        continue;

                    text = "";

                    if (string.CompareOrdinal(type, "UIStaticText") == 0 || string.CompareOrdinal(type, "UITextEdit") == 0)
                    {
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref x).Number(ref y).Number(ref width)
                            .Number(ref height).Quote().Quoted(ref text).Count;
                        if (count != 6 && count != 7)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TextParams @params = AddControl<UIPage.TextParams>(controls, type, name, x, y, width,
                            height);
                        @params.text = CopyWideString(text);
                    }
                    else if (string.CompareOrdinal(type, "UITextMsgButton") == 0)
                    {
                        float message = 0.0f;
                        model = "";
                        int ids = 0;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref x).Number(ref y).Number(ref width)
                            .Number(ref height).Quote().Quoted(ref text).Quote().Number(ref message).Quote().Quoted(ref model).Quote()
                            .Integer(ref ids).Count;
                        if (count < 7 || count > 10)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TextMsgButtonParams @params = AddControl<UIPage.TextMsgButtonParams>(controls, type, name,
                            x, y, width, height);
                        @params.text = CopyWideString(text);
                        @params.message = FloatToInt(message);
                        @params.ids = (uint)ids;
                        if (string.CompareOrdinal(model, NO_MODEL) == 0)
                            @params.model = null;
                        else if (model.Length != 0 && string.CompareOrdinal(model, DEFAULT_MODEL) != 0)
                            @params.model = model;
                        else
                            @params.model = DEFAULT_MODEL;
                    }
                    else if (string.CompareOrdinal(type, "UIListBox") == 0 || string.CompareOrdinal(type, "UIWinDeform") == 0 ||
                        string.CompareOrdinal(type, "UIRichTextWin") == 0 || string.CompareOrdinal(type, "UIShipViewControl") == 0)
                    {
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref x).Number(ref y).Number(ref width)
                            .Number(ref height).Count;
                        if (count != 6)
                        {
                            result = false;
                            break;
                        }

                        AddControl<UIPage.SizeParams>(controls, type, name, x, y, width, height);
                    }
                    else if (string.CompareOrdinal(type, "UIWinObject") == 0)
                    {
                        float distance = 0.0f;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref x).Number(ref y).Number(ref width)
                            .Number(ref height).Number(ref distance).Word(ref text).Count;
                        if (count != 8)
                        {
                            result = false;
                            break;
                        }

                        UIPage.WinObjectParams @params = AddControl<UIPage.WinObjectParams>(controls, type, name, x, y,
                            width, height);
                        @params.file = text;
                        @params.distance = distance;
                    }
                    else if (string.CompareOrdinal(type, "UIFastTable") == 0)
                    {
                        float rows = 0.0f, columns = 0.0f;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref x).Number(ref y).Number(ref width)
                            .Number(ref height).Number(ref rows).Number(ref columns).Count;
                        if (count != 8)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TableParams @params = AddControl<UIPage.TableParams>(controls, type, name, x, y, width,
                            height);
                        @params.columns = (uint)FloatToLong(columns);
                        @params.rows = (uint)FloatToLong(rows);
                    }
                    else if (string.CompareOrdinal(type, "UIScroll") == 0 || string.CompareOrdinal(type, "UICycle") == 0)
                    {
                        float first = 0.0f, last = 0.0f, pageSize = 0.0f, step = 0.0f;
                        int horizontal = 0;
                        int count = new LineReader(line).Word(ref type).Word(ref name).Number(ref x).Number(ref y).Number(ref width)
                            .Number(ref height).Number(ref first).Number(ref last).Number(ref pageSize).Number(ref step)
                            .Integer(ref horizontal).Count;
                        if (count != 10 && count != 11)
                        {
                            result = false;
                            break;
                        }

                        UIPage.ScrollParams @params = AddControl<UIPage.ScrollParams>(controls, type, name, x, y, width,
                            height);
                        @params.first = first;
                        @params.last = last;
                        @params.page = pageSize;
                        @params.step = step;
                        @params.horizontal = horizontal != 0;
                    }
                    else
                    {
                        result = false;
                        break;
                    }
                }

                if (result)
                {
                    page.controls = new UIPage.ControlDesc?[controls.Count + 1];

                    int control = 0;
                    foreach (UIPage.ControlDesc? desc in controls)
                        page.controls[control++] = desc;
                    page.controls[control] = null;
                }
            }

            return result;
        }

        private sealed class LineReader(string line)
        {
            private int position;
            private bool failed;

            public int Count { get; private set; }

            public static bool IsSpace(char c) => c == ' ' || c is >= '\t' and <= '\r';

            public LineReader Word(ref string word)
            {
                if (failed)
                    return this;
                SkipSpace();
                int start = position;
                while (position < line.Length && !IsSpace(line[position]))
                    position++;
                return Read(start, ref word, line[start..position]);
            }

            public LineReader Number(ref float value)
            {
                if (failed)
                    return this;
                SkipSpace();
                int start = position;
                position = NumberEnd(start, fraction: true);
                if (position == start)
                    return Read(start, ref value, 0.0f);
                return Read(start, ref value, (float)double.Parse(line.AsSpan(start, position - start), NumberStyles.Float,
                    CultureInfo.InvariantCulture));
            }

            public LineReader Integer(ref int value)
            {
                if (failed)
                    return this;
                SkipSpace();
                int start = position;
                position = NumberEnd(start, fraction: false);
                return Read(start, ref value, LeadingNumber.Integer(line[start..position]));
            }

            public LineReader Quote()
            {
                if (failed)
                    return this;
                SkipSpace();
                if (position < line.Length && line[position] == '"')
                    position++;
                else
                    failed = true;
                return this;
            }

            public LineReader Quoted(ref string text)
            {
                if (failed)
                    return this;
                int start = position;
                int quote = line.IndexOf('"', position);
                position = quote >= 0 ? quote : line.Length;
                return Read(start, ref text, line[start..position]);
            }

            private LineReader Read<T>(int start, ref T target, T value)
            {
                if (position == start)
                {
                    failed = true;
                    return this;
                }
                target = value;
                Count++;
                return this;
            }

            private void SkipSpace()
            {
                while (position < line.Length && IsSpace(line[position]))
                    position++;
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

        public UIPage.PageDesc? get_page()
        {
            return page;
        }
    }
}

public static partial class Globals
{
    internal static string?[] CensusPages_PAGES =
    {
        "Interface\\intro\\PAGE_ServerSelect.page",
        "Interface\\intro\\PAGE_AccountSelect.page",
        "Interface\\intro\\PAGE_CharacterSelect.page",
        "Interface\\intro\\PAGE_CharSelectSingle.page",
        "Interface\\intro\\PAGE_CharacterCreate.page",
    };

    public static void CensusPages(CensusWriter census)
    {
        census.section("client.page");
        foreach (string? file in CensusPages_PAGES)
        {
            UIPage.PageLoader loader = new UIPage.PageLoader();
            bool loaded = loader.load(file);
            using CensusScope scope = new CensusScope(census, $"page {file}");
            census.flag("loaded", loaded);
            int index = 0;
            foreach (UIPage.ControlDesc? control in loader.controls)
            {
                using CensusScope element = new CensusScope(census, $"control[{index++}]");
                census.text("type", control!.type);
                census.text("name", control.name);
                census.real("x", control.x);
                census.real("y", control.y);

                UIPage.SizeParams size = (UIPage.SizeParams)control.@params!;
                census.real("params.width", size.width);
                census.real("params.height", size.height);
                string? type = control.type;
                if (string.CompareOrdinal(type, "UIStaticText") == 0 || string.CompareOrdinal(type, "UITextEdit") == 0 || string.CompareOrdinal(type, "UITextMsgButton") == 0)
                {
                    UIPage.TextParams text = (UIPage.TextParams)control.@params!;
                    census.wide("params.text", text.text);
                }
                if (string.CompareOrdinal(type, "UITextMsgButton") == 0)
                {
                    UIPage.TextMsgButtonParams button = (UIPage.TextMsgButtonParams)control.@params!;
                    census.integer("params.message", button.message);
                    census.integer("params.ids", button.ids);
                    census.text("params.model", button.model);
                }
                else if (string.CompareOrdinal(type, "UIWinObject") == 0)
                {
                    UIPage.WinObjectParams @object = (UIPage.WinObjectParams)control.@params!;
                    census.text("params.file", @object.file);
                    census.real("params.distance", @object.distance);
                }
                else if (string.CompareOrdinal(type, "UIFastTable") == 0)
                {
                    UIPage.TableParams table = (UIPage.TableParams)control.@params!;
                    census.integer("params.rows", table.rows);
                    census.integer("params.columns", table.columns);
                }
                else if (string.CompareOrdinal(type, "UIScroll") == 0 || string.CompareOrdinal(type, "UICycle") == 0)
                {
                    UIPage.ScrollParams scroll = (UIPage.ScrollParams)control.@params!;
                    census.real("params.first", scroll.first);
                    census.real("params.last", scroll.last);
                    census.real("params.page", scroll.page);
                    census.real("params.step", scroll.step);
                    census.flag("params.horizontal", scroll.horizontal);
                }
            }
            census.integer("control.count", index);
        }
    }
}

internal static partial class UIPage_cpp
{
    internal const float PAGE_DEPTH_OFFSET = -1e-8f;
    internal const string DEFAULT_MODEL = "<default>";
    internal const string NO_MODEL = "<none>";

    public partial class Page : UIPage.IUIPage
    {
        protected virtual void Destruct()
        {
            clear();
        }

        public void Delete() => Destruct();

        public virtual Win3D? find(string? name)
        {
            return windows.TryGetValue(name!, out Win3D? window) ? window : null;
        }

        public bool init(UIPage.PageDesc? desc, in Transform transform, Win3D? parent)
        {
            clear();
            return create(desc.controls, parent, transform);
        }

        private void clear()
        {
            foreach (Win3D? window in windows.Values)
                window?.Delete();
            windows.Clear();
        }

        private bool create(UIPage.ControlDesc?[]? descs, Win3D? parent, in Transform transform)
        {
            if (descs == null)
                return true;

            for (int p = 0; descs[p] != null; p++)
            {
                UIPage.ControlDesc desc = descs[p]!;
                Win3D? window = Win3D_CreateWindow(desc.name, desc.type, parent,
                    desc.@params);
                if (window == null)
                    return false;

                Transform place = Transform.Identity;
                place.Translation = new Vector(desc.x, desc.y, 0.0f);
                window.place(transform * place);
                windows[desc.name!] = window;
            }
            return true;
        }

        private SortedDictionary<string, Win3D?> windows = new(StringComparer.Ordinal);
    }

    internal static UIPage.IUIPage? CreatePage(UIPage.PageDesc? desc, in Transform transform, Win3D? parent)
    {
        Page page = new Page();
        if (!page.init(desc, transform, parent))
        {
            page.Delete();
            return null;
        }
        return page;
    }

    internal static string? CopyWideString(string? str)
    {
        int length = str!.Length;
        char[] copy = new char[length];
        for (int i = 0; i < length; i++)
            copy[i] = (char)(sbyte)str[i];
        return new string(copy);
    }

    internal static Params AddControl<Params>(List<UIPage.ControlDesc?> controls, string? type,
        string? name, float x, float y, float width, float height) where Params : UIPage.SizeParams, new()
    {
        UIPage.ControlDesc desc = new UIPage.ControlDesc();
        desc.x = x;
        desc.y = y;
        desc.type = type;
        desc.name = name;

        Params @params = new Params();
        desc.@params = @params;
        @params.width = width;
        @params.height = height;
        controls.Add(desc);
        return @params;
    }
}
