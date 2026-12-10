
namespace Liberty.Client;

public static partial class UIPage
{
    public partial class ControlDesc
    {
        public string? type;
        public object? @params;
        public string? name;
        public float x;
        public float y;
        public float width;
        public float height;
        public UIPage.ControlDesc?[]? children;
    }

    public partial class PageDesc
    {
        public float aspect;
        public UIPage.ControlDesc?[]? controls;

        public void Zero()
        {
            aspect = 0.0f;
            controls = null;
        }
    }

    public partial class SizeParams
    {
        public float width;
        public float height;
    }

    public partial class TextParams : UIPage.SizeParams
    {
        public string? text;
    }

    public partial class TextMsgButtonParams : UIPage.TextParams
    {
        public int message;
        public uint ids;
        public string? model;
    }

    public partial class WinObjectParams : UIPage.SizeParams
    {
        public string? file;
        public float distance;
    }

    public partial class TableParams : UIPage.SizeParams
    {
        public uint rows;
        public uint columns;
    }

    public partial class ScrollParams : UIPage.SizeParams
    {
        public float first;
        public float last;
        public float page;
        public float step;
        public bool horizontal;
    }

    public partial class Allocations : StdSet<object?>
    {
        protected virtual void Destruct()
        {
            free();
        }

        public void Delete() => Destruct();

        public void add(object? p)
        {
            insert(p);
        }

        public void free()
        {
            Iterator it = begin();
            while (it != end())
            {
                it = erase(it);
            }
        }
    }

    public partial class PageLoader
    {
        public void clear()
        {
            allocations.free();
            controls.clear();
            page.Zero();
        }

        public StdList<UIPage.ControlDesc?> controls = new();
        public UIPage.PageDesc page = new();
        public UIPage.Allocations allocations = new();
    }

    public partial interface IUIPage
    {
        int get_count();

        string? get_name(int index);

        Win3D? get_window(int index);

        Win3D? find(string? name);
    }

    public partial class MasterWin : Win3D, UIPage.IUIPage, Event.Handler
    {
        public virtual bool handle(int @event)
        {
            return false;
        }

        public UIPage.PageDesc? desc;
        public UIPage.IUIPage? page;
    }

    public partial class WinPtr<T>
    {
        public WinPtr()
        {
            window = default;
        }

        public UIPage.WinPtr<T> CopyFrom(Win3D? win)
        {
            window = (T?)(object?)win;
            return this;
        }

        public T? Arrow()
        {
            return window;
        }

        public T? ToT()
        {
            return window;
        }

        public T? window;
    }
}
