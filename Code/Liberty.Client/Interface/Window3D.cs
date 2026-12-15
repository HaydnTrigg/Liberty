using System;
namespace Liberty.Client.Interface;

public class Window3D : LinkTree<Window3D>
{
    public Window3D()
    {
        Type = null;
        NextCapture = null;
        Active = false;
        Visible = false;
        IsClosed = false;
        Pickable = true;
        ZOrder = 0;
        PickOrder = 0;
        Layer = 0;
    }

    protected virtual void Destruct()
    {
        OnCloseOwn();
    }

    public void Delete() => Destruct();

    public virtual WindowControl? AsControl()
    {
        return null;
    }

    public virtual bool IsDescendantOf(Window3D? window)
    {
        if (Parent == window)
        {
            return true;
        }
        if (Parent != null)
        {
            return Parent.IsDescendantOf(window);
        }
        return false;
    }

    public virtual bool HitTest(in Vector mouse)
    {
        return false;
    }

    public virtual void MoveTo(in Vector position)
    {
        MoveToOwn(position);
    }

    public void MoveToOwn(in Vector position)
    {
        Transform.Translation = position;
    }

    public virtual void TurnTo(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
    }

    public virtual void Place(in Transform placement)
    {
        TurnTo(placement.Orientation);
        MoveTo(placement.Translation);
    }

    public virtual bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        return SetupOwn(parent);
    }

    protected static T RequireSetup<T>(IWindowSetup? setup)
        where T : class, IWindowSetup
    {
        return (T)(setup ?? throw new InvalidOperationException($"The window needs a {typeof(T).Name}."));
    }

    public bool SetupOwn(Window3D? parent)
    {
        WindowManager.SetParent(this, parent);
        WindowManager.Open(this);
        IsClosed = false;
        Active = true;
        Visible = true;
        return true;
    }

    public virtual void OnClose()
    {
        OnCloseOwn();
    }

    public void OnCloseOwn()
    {
        Active = false;
        Visible = false;
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.OnClose();
        }
        WindowManager.Close(this);
    }

    public virtual void Update()
    {
        UpdateOwn();
    }

    public void UpdateOwn()
    {
        Window3D? window = Child;
        while (window != null)
        {
            Window3D? next = window.Next;
            if (window.Active)
            {
                window.Update();
            }
            else
            {
                window.UpdateDisabled();
            }
            window = next;
        }
    }

    public virtual void UpdateDisabled()
    {
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (!window.Active)
            {
                window.UpdateDisabled();
            }
        }
    }

    public virtual void OnMouseOver(in Vector mouse)
    {
    }

    public virtual void OnMouseEnter(in Vector mouse)
    {
    }

    public virtual void OnMouseLeave(in Vector mouse)
    {
    }

    public virtual bool OnMouseWheel()
    {
        return false;
    }

    public virtual bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (Parent != null)
        {
            return Parent.OnMouseButton(mouseEvent);
        }
        return false;
    }

    public virtual bool OnKey(int key, in WindowKey state)
    {
        return false;
    }

    public virtual bool OnCharacter()
    {
        return false;
    }

    public virtual bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        return false;
    }

    public virtual int GetPickOrder()
    {
        return (int)PickOrder;
    }

    public void Show()
    {
        Active = true;
        Visible = true;
    }

    public void Hide()
    {
        Active = false;
        Visible = false;
    }

    public void SetShown(bool shown)
    {
        if (shown)
        {
            Show();
        }
        else
        {
            Hide();
        }
    }

    public string? Type;

    public string? Name = "";

    public Window3D? NextCapture;

    public Transform Transform = Transform.Identity;

    public bool Active;

    public bool Visible;

    public bool IsClosed;

    public bool Pickable;

    public uint ZOrder;

    public uint PickOrder;

    public uint Layer;

    public virtual void Draw()
    {
        DrawOwn();
    }

    public void DrawOwn()
    {
        WindowManager.DrawList list = new();
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (window.Visible)
            {
                list.Add(window);
            }
        }
        for (int windowIndex = 0; windowIndex < list.Count; windowIndex++)
        {
            list.Windows[windowIndex].Draw();
        }
    }
}
