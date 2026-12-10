
namespace Liberty.Client;
using static Liberty.Client.ScriptCamera_cpp;

public partial class Thorn_Camera
{
    public Thorn_Camera(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        index = -1;
    }

    public void create(BaseCamera? camera, int priority, bool may_be_active)
    {
        index = Cameras().add(priority, camera, may_be_active);
    }

    public override void stop()
    {
        if (index != -1)
        {
            Cameras().remove(index);
        }
    }

    public override void SetPosition(Vector position)
    {
        if (index == -1)
        {
            return;
        }
        Cameras().set_position(index, csys.trans_from_frame(position));
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (index == -1)
        {
            return;
        }
        Cameras().set_orientation(index, csys.trans_from_frame(orientation));
    }

    public override void GetPosition(ref Vector position)
    {
        if (index == -1)
        {
            return;
        }
        position = csys.trans_to_frame(Cameras().slot[index].position);
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (index == -1)
        {
            return;
        }
        orientation = csys.trans_to_frame(Cameras().slot[index].orientation);
    }

    public override void SetHFov(float fov)
    {
        if (index == -1)
        {
            return;
        }
        Cameras().set_fov(index, fov);
    }

    public override void SetNearPlaneDistance(float distance)
    {
        if (index == -1)
        {
            return;
        }
        Cameras().set_znear(index, distance);
    }

    public override void SetFarPlaneDistance(float distance)
    {
        if (index == -1)
        {
            return;
        }
        Cameras().set_zfar(index, distance);
    }

    public override void GetHFov(ref float fov)
    {
        if (index == -1)
        {
            return;
        }
        fov = Cameras().slot[index].fov;
    }

    public override void GetNearPlaneDistance(ref float distance)
    {
        if (index == -1)
        {
            return;
        }
        distance = Cameras().slot[index].znear;
    }

    public override void GetFarPlaneDistance(ref float distance)
    {
        if (index == -1)
        {
            return;
        }
        distance = Cameras().slot[index].zfar;
    }
}

public partial class Thorn_CameraReference
{
    public Thorn_CameraReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        reference = null;
    }

    public override int get_instance()
    {
        if (reference != null)
        {
            return reference.get_instance();
        }
        ReportInvalidReference(label);
        return -1;
    }

    public override void SetPosition(Vector position)
    {
        if (reference != null)
        {
            reference.SetPosition(position);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.SetOrientation(orientation);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void GetPosition(ref Vector position)
    {
        if (reference != null)
        {
            reference.GetPosition(ref position);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.GetOrientation(ref orientation);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void SetHFov(float fov)
    {
        if (reference != null)
        {
            reference.SetHFov(fov);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void SetNearPlaneDistance(float distance)
    {
        if (reference != null)
        {
            reference.SetNearPlaneDistance(distance);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void SetFarPlaneDistance(float distance)
    {
        if (reference != null)
        {
            reference.SetFarPlaneDistance(distance);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void GetHFov(ref float fov)
    {
        if (reference != null)
        {
            reference.GetHFov(ref fov);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void GetNearPlaneDistance(ref float distance)
    {
        if (reference != null)
        {
            reference.GetNearPlaneDistance(ref distance);
            return;
        }
        ReportInvalidReference(label);
    }

    public override void GetFarPlaneDistance(ref float distance)
    {
        if (reference != null)
        {
            reference.GetFarPlaneDistance(ref distance);
            return;
        }
        ReportInvalidReference(label);
    }
}

internal static partial class ScriptCamera_cpp
{
    internal const int MAX_SCRIPT_CAMERAS = 256;
    internal const int LOWEST_CAMERA_PRIORITY = -256;

    public partial class ScriptCameraSlot
    {
        public void reset()
        {
            camera = null;
            position = new Vector(0.0f, 0.0f, 0.0f);
            orientation = Matrix3.Identity;
            fov = 35.0f;
            znear = 0.25f;
            zfar = 1000000.0f;
        }

        public BaseCamera? camera;
        public Vector position;
        public Matrix3 orientation;
        public float fov;
        public float znear;
        public float zfar;
    }

    public partial class ScriptCameras
    {
        public ScriptCameras()
        {
            for (int i = 0; i < MAX_SCRIPT_CAMERAS; i++)
            {
                slot[i].reset();
                priority[i] = -1;
                active[i] = false;
                used[i] = false;
            }
            current = -1;
        }

        public int add(int camera_priority, BaseCamera? base_camera, bool may_be_active)
        {
            int i = 0;
            while (i < MAX_SCRIPT_CAMERAS && used[i])
            {
                i++;
            }
            if (i == MAX_SCRIPT_CAMERAS)
            {
                return -1;
            }

            slot[i].reset();
            slot[i].camera = base_camera;
            priority[i] = camera_priority;
            active[i] = may_be_active;
            used[i] = true;

            int highest = current != -1 ? priority[current] : LOWEST_CAMERA_PRIORITY;
            if (may_be_active && camera_priority > highest)
            {
                current = i;
            }
            return i;
        }

        public void remove(int index)
        {
            bool was_current = index == current;

            slot[index].reset();
            priority[index] = -1;
            active[index] = false;
            used[index] = false;

            if (!was_current)
            {
                return;
            }

            int highest = LOWEST_CAMERA_PRIORITY;
            int next = -1;
            for (int i = 0; i < MAX_SCRIPT_CAMERAS; i++)
            {
                if (used[i] && active[i] && priority[i] > highest)
                {
                    highest = priority[i];
                    next = i;
                }
            }

            current = next;
            if (next != -1)
            {
                ScriptCameraSlot c = slot[next];
                BaseCamera_SetPosition(c.camera, c.position);
                BaseCamera_SetOrientation(c.camera, c.orientation);
                BaseCamera_SetFov(c.camera, c.fov);
                BaseCamera_SetZNear(c.camera, c.znear);
                BaseCamera_SetZFar(c.camera, c.zfar);
            }
        }

        public void set_position(int i, in Vector position)
        {
            slot[i].position = position;
            if (i == current)
            {
                BaseCamera_SetPosition(slot[i].camera, position);
            }
        }

        public void set_orientation(int i, in Matrix3 orientation)
        {
            slot[i].orientation = orientation;
            if (i == current)
            {
                BaseCamera_SetOrientation(slot[i].camera, orientation);
            }
        }

        public void set_fov(int i, float fov)
        {
            slot[i].fov = fov;
            if (i == current)
            {
                BaseCamera_SetFov(slot[i].camera, fov);
            }
        }

        public void set_znear(int i, float znear)
        {
            slot[i].znear = znear;
            if (i == current)
            {
                BaseCamera_SetZNear(slot[i].camera, znear);
            }
        }

        public void set_zfar(int i, float zfar)
        {
            slot[i].zfar = zfar;
            if (i == current)
            {
                BaseCamera_SetZFar(slot[i].camera, zfar);
            }
        }

        internal ScriptCameraSlot[] slot = Arrays.New<ScriptCameraSlot>(256);
        public int[] priority = new int[256];
        public bool[] active = new bool[256];
        public bool[] used = new bool[256];
        public int current;
    }

    internal static ScriptCameras? Cameras_cameras;

    internal static ScriptCameras Cameras()
    {
        Cameras_cameras ??= new ScriptCameras();
        return Cameras_cameras;
    }

    internal static void ReportInvalidReference(string? label)
    {
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Using invalid camera reference %s\n", "Lancer/gf/ScriptCamera.cpp", 188, label);
    }
}
