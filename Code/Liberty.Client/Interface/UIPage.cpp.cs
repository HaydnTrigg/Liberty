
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

        public virtual int get_count()
        {
            return page != null ? page.get_count() : 0;
        }

        public virtual string? get_name(int index)
        {
            return page != null ? page.get_name(index) : null;
        }

        public virtual Win3D? get_window(int index)
        {
            return page != null ? page.get_window(index) : null;
        }

        public virtual Win3D? find(string? name)
        {
            return page != null ? page.find(name) : null;
        }

        public override bool setup(Win3D? parent, MsgArg param)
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
                string line = "";
                string type = "";
                string name = "";
                string text = "";
                string model = "";
                float x = 0.0f, y = 0.0f, width = 0.0f, height = 0.0f;

                result = true;
                foreach (string fileLine in ReadTextLines(content, 256))
                {
                    line = Text.FromWide(fileLine);
                    if (CRuntime.CharAt(line, 0) == '#' || CRuntime.isspace(CRuntime.CharAt(line, 0)))
                        continue;
                    int scanned = CFormat.Sscanf(line, "%s", out ScanValues values);
                    values.Assign(0, ref type);
                    if (scanned != 1)
                        continue;

                    text = "";

                    if (string.CompareOrdinal(type, "UIStaticText") == 0 || string.CompareOrdinal(type, "UITextEdit") == 0)
                    {
                        int count = CFormat.Sscanf(line, "%s %s %f %f %f %f \"%[^\"]", out values);
                        values.Assign(0, ref type);
                        values.Assign(1, ref name);
                        values.Assign(2, ref x);
                        values.Assign(3, ref y);
                        values.Assign(4, ref width);
                        values.Assign(5, ref height);
                        values.Assign(6, ref text);
                        if (count != 6 && count != 7)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TextParams @params = AddControl<UIPage.TextParams>(allocations, controls, type, name, x, y, width,
                            height);
                        @params.text = CopyWideString(allocations, text);
                    }
                    else if (string.CompareOrdinal(type, "UITextMsgButton") == 0)
                    {
                        float message = 0.0f;
                        model = "";
                        int ids = 0;
                        int count = CFormat.Sscanf(line, "%s %s %f %f %f %f \"%[^\"]\" %f \"%[^\"]\" %d", out values);
                        values.Assign(0, ref type);
                        values.Assign(1, ref name);
                        values.Assign(2, ref x);
                        values.Assign(3, ref y);
                        values.Assign(4, ref width);
                        values.Assign(5, ref height);
                        values.Assign(6, ref text);
                        values.Assign(7, ref message);
                        values.Assign(8, ref model);
                        values.Assign(9, ref ids);
                        if (count < 7 || count > 10)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TextMsgButtonParams @params = AddControl<UIPage.TextMsgButtonParams>(allocations, controls, type, name,
                            x, y, width, height);
                        @params.text = CopyWideString(allocations, text);
                        @params.message = FloatToInt(message);
                        @params.ids = (uint)ids;
                        if (string.CompareOrdinal(model, NO_MODEL) == 0)
                            @params.model = null;
                        else if (model.Length != 0 && string.CompareOrdinal(model, DEFAULT_MODEL) != 0)
                            @params.model = CopyString(allocations, model);
                        else
                            @params.model = DEFAULT_MODEL;
                    }
                    else if (string.CompareOrdinal(type, "UIListBox") == 0 || string.CompareOrdinal(type, "UIWinDeform") == 0 ||
                        string.CompareOrdinal(type, "UIRichTextWin") == 0 || string.CompareOrdinal(type, "UIShipViewControl") == 0)
                    {
                        int count = CFormat.Sscanf(line, "%s %s %f %f %f %f", out values);
                        values.Assign(0, ref type);
                        values.Assign(1, ref name);
                        values.Assign(2, ref x);
                        values.Assign(3, ref y);
                        values.Assign(4, ref width);
                        values.Assign(5, ref height);
                        if (count != 6)
                        {
                            result = false;
                            break;
                        }

                        AddControl<UIPage.SizeParams>(allocations, controls, type, name, x, y, width, height);
                    }
                    else if (string.CompareOrdinal(type, "UIWinObject") == 0)
                    {
                        float distance = 0.0f;
                        int count = CFormat.Sscanf(line, "%s %s %f %f %f %f %f %s", out values);
                        values.Assign(0, ref type);
                        values.Assign(1, ref name);
                        values.Assign(2, ref x);
                        values.Assign(3, ref y);
                        values.Assign(4, ref width);
                        values.Assign(5, ref height);
                        values.Assign(6, ref distance);
                        values.Assign(7, ref text);
                        if (count != 8)
                        {
                            result = false;
                            break;
                        }

                        UIPage.WinObjectParams @params = AddControl<UIPage.WinObjectParams>(allocations, controls, type, name, x, y,
                            width, height);
                        @params.file = CopyString(allocations, text);
                        @params.distance = distance;
                    }
                    else if (string.CompareOrdinal(type, "UITable") == 0 || string.CompareOrdinal(type, "UIFastTable") == 0)
                    {
                        float rows = 0.0f, columns = 0.0f;
                        int count = CFormat.Sscanf(line, "%s %s %f %f %f %f %f %f", out values);
                        values.Assign(0, ref type);
                        values.Assign(1, ref name);
                        values.Assign(2, ref x);
                        values.Assign(3, ref y);
                        values.Assign(4, ref width);
                        values.Assign(5, ref height);
                        values.Assign(6, ref rows);
                        values.Assign(7, ref columns);
                        if (count != 8)
                        {
                            result = false;
                            break;
                        }

                        UIPage.TableParams @params = AddControl<UIPage.TableParams>(allocations, controls, type, name, x, y, width,
                            height);
                        @params.columns = (uint)FloatToLong(columns);
                        @params.rows = (uint)FloatToLong(rows);
                    }
                    else if (string.CompareOrdinal(type, "UIScroll") == 0 || string.CompareOrdinal(type, "UICycle") == 0)
                    {
                        float first = 0.0f, last = 0.0f, pageSize = 0.0f, step = 0.0f;
                        int horizontal = 0;
                        int count = CFormat.Sscanf(line, "%s %s %f %f %f %f %f %f %f %f %d", out values);
                        values.Assign(0, ref type);
                        values.Assign(1, ref name);
                        values.Assign(2, ref x);
                        values.Assign(3, ref y);
                        values.Assign(4, ref width);
                        values.Assign(5, ref height);
                        values.Assign(6, ref first);
                        values.Assign(7, ref last);
                        values.Assign(8, ref pageSize);
                        values.Assign(9, ref step);
                        values.Assign(10, ref horizontal);
                        if (count != 10 && count != 11)
                        {
                            result = false;
                            break;
                        }

                        UIPage.ScrollParams @params = AddControl<UIPage.ScrollParams>(allocations, controls, type, name, x, y, width,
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
                    page.aspect = PAGE_ASPECT;
                    page.controls = new UIPage.ControlDesc?[controls.size() + 1];
                    allocations.add(page.controls);

                    int control = 0;
                    foreach (UIPage.ControlDesc? desc in controls)
                        page.controls[control++] = desc;
                    page.controls[control] = null;
                }
            }

            return result;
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
            using CensusScope scope = new CensusScope(census, "page %s", file);
            census.flag("loaded", loaded);
            census.real("aspect", loader.page.aspect);
            int index = 0;
            foreach (UIPage.ControlDesc? control in loader.controls)
            {
                using CensusScope element = new CensusScope(census, "control[%d]", index++);
                census.text("type", control!.type);
                census.text("name", control.name);
                census.real("x", control.x);
                census.real("y", control.y);
                census.real("width", control.width);
                census.real("height", control.height);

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
                else if (string.CompareOrdinal(type, "UITable") == 0 || string.CompareOrdinal(type, "UIFastTable") == 0)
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
    internal const float PAGE_ASPECT = 1.3333f;
    internal static string DEFAULT_MODEL { get; set => field = Text.Fit(value, 9); } = "<default>";
    internal static string NO_MODEL { get; set => field = Text.Fit(value, 6); } = "<none>";

    public partial class Page : UIPage.IUIPage
    {
        protected virtual void Destruct()
        {
            clear();
        }

        public void Delete() => Destruct();

        public virtual int get_count()
        {
            return windows.size();
        }

        public virtual string? get_name(int index)
        {
            StdMap<string, Win3D?>.Iterator it = at(index);
            return it != windows.end() ? it.Value.first : null;
        }

        public virtual Win3D? get_window(int index)
        {
            StdMap<string, Win3D?>.Iterator it = at(index);
            return it != windows.end() ? it.Value.second : null;
        }

        public virtual Win3D? find(string? name)
        {
            StdMap<string, Win3D?>.Iterator it = windows.find(name!);
            return it != windows.end() ? it.Value.second : null;
        }

        public bool init(UIPage.PageDesc? desc, in Transform transform, Win3D? parent)
        {
            clear();
            aspect = desc!.aspect;
            return create(desc.controls, parent, transform);
        }

        private StdMap<string, Win3D?>.Iterator at(int index)
        {
            StdMap<string, Win3D?>.Iterator it = windows.begin();
            while (it != windows.end() && index-- != 0)
                ++it;
            return it;
        }

        private void clear()
        {
            foreach (ref StdPair<string, Win3D?> entry in windows)
                entry.second?.Delete();
            windows.clear();
        }

        private bool create(UIPage.ControlDesc?[]? descs, Win3D? parent, in Transform transform)
        {
            bool result = true;
            if (descs == null)
                return result;

            for (int p = 0; descs[p] != null; p++)
            {
                UIPage.ControlDesc desc = descs[p]!;
                Win3D? window = Win3D_CreateWindow(desc.name, desc.type, parent,
                    MsgArg.Of(desc.@params));
                if (window == null)
                    return false;

                Transform place = Transform.Identity;
                place.Translation = new Vector(desc.x, desc.y, 0.0f);
                window.place(transform * place);
                windows[desc.name!] = window;
                result = create(desc.children, window, transform);
            }
            return result;
        }

        private StdMap<string, Win3D?> windows = new();
        private float aspect = 1.0f;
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

    internal static T Allocate<T>(UIPage.Allocations allocations) where T : class, new()
    {
        T p = new T();
        allocations.add(p);
        return p;
    }

    internal static string? CopyString(UIPage.Allocations allocations, string? str)
    {
        string copy = str!;
        allocations.add(copy);
        return copy;
    }

    internal static string? CopyWideString(UIPage.Allocations allocations, string? str)
    {
        int length = str!.Length;
        char[] copy = new char[length];
        for (int i = 0; i < length; i++)
            copy[i] = (char)(sbyte)str[i];
        string result = new string(copy);
        allocations.add(result);
        return result;
    }

    internal static Params AddControl<Params>(UIPage.Allocations allocations, StdList<UIPage.ControlDesc?> controls, string? type,
        string? name, float x, float y, float width, float height) where Params : UIPage.SizeParams, new()
    {
        UIPage.ControlDesc desc = Allocate<UIPage.ControlDesc>(allocations);
        desc.height = height;
        desc.width = width;
        desc.x = x;
        desc.y = y;
        desc.children = null;
        desc.type = CopyString(allocations, type);
        desc.name = CopyString(allocations, name);

        Params @params = Allocate<Params>(allocations);
        desc.@params = @params;
        @params.width = width;
        @params.height = height;
        controls.push_back(desc);
        return @params;
    }
}
