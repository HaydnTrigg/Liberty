global using static Liberty.Client.ScrollControl_h;

namespace Liberty.Client;

public partial class ScrollControl : WinControl
{
    public Object3D backMesh = new();
    public Vector backOffset;
    public Transform backTransform = Transform.Identity;
    public WinSize backMouse = new();
    public bool backNoMeshRender;
    public Transform backHp = Transform.Identity;
    public Object3D nextbMesh = new();
    public Vector nextbOffset;
    public Transform nextbTransform = Transform.Identity;
    public WinSize nextbMouse = new();
    public bool nextbNoMeshRender;
    public Transform nextbHp = Transform.Identity;
    public Object3D prevbMesh = new();
    public Vector prevbOffset;
    public Transform prevbTransform = Transform.Identity;
    public WinSize prevbMouse = new();
    public bool prevbNoMeshRender;
    public Transform prevbHp = Transform.Identity;
    public Object3D thumbMesh = new();
    public Transform thumbTransform0 = Transform.Identity;
    public Transform thumbTransform1 = Transform.Identity;
    public Vector thumbOffset0;
    public Vector thumbOffset1;
    public Transform thumbTransform = Transform.Identity;
    public WinSize thumbMouse = new();
    public bool thumbNoMeshRender;
    public Transform thumbHp0 = Transform.Identity;
    public Transform thumbHp1 = Transform.Identity;
    public int minRange;
    public int maxRange;
    public int pageSize;
    public int scrollPosition;
    public int lineSize;
    public bool sliderBehavior;
    public bool thumbVisible;
    public float repeatTime;
    public bool dragging;
    public bool paging;
    public bool nextbPressed;
    public bool prevbPressed;
    public bool thumbHover;
    public bool nextbHover;
    public bool prevbHover;
    public bool pageBack;
}

public static partial class ScrollControl_h
{
    public const int SCROLLCONTROL_GET_MAX = 0x39;
    public const int SCROLLCONTROL_GET_MIN = 0x3A;
    public const int SCROLLCONTROL_SET_PAGE_SIZE = 0x3C;
    public const int SCROLLCONTROL_GET_PAGE_SIZE = 0x3D;
}
