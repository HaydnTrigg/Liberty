using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Bases;

public class ThornCamera : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public int TableIndex;

    public ThornCamera(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        TableIndex = -1;
    }

    public void Create(BaseCamera? camera, int priority, bool mayBeActive)
    {
        TableIndex = Table().Add(priority, camera, mayBeActive);
    }

    public override void Stop()
    {
        if (TableIndex != -1)
        {
            Table().Remove(TableIndex);
        }
    }

    public override void SetPosition(Vector position)
    {
        if (TableIndex == -1)
        {
            return;
        }
        Table().SetPosition(TableIndex, SceneFrame.TransformFromFrame(position));
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (TableIndex == -1)
        {
            return;
        }
        Table().SetOrientation(TableIndex, SceneFrame.TransformFromFrame(orientation));
    }

    public override void GetPosition(ref Vector position)
    {
        if (TableIndex == -1)
        {
            return;
        }
        position = SceneFrame.TransformToFrame(Table()._entries[TableIndex].Position);
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (TableIndex == -1)
        {
            return;
        }
        orientation = SceneFrame.TransformToFrame(Table()._entries[TableIndex].Orientation);
    }

    public override void SetHorizontalFov(float fov)
    {
        if (TableIndex == -1)
        {
            return;
        }
        Table().SetFov(TableIndex, fov);
    }

    public override void SetNearPlaneDistance(float distance)
    {
        if (TableIndex == -1)
        {
            return;
        }
        Table().SetNearPlane(TableIndex, distance);
    }

    public override void SetFarPlaneDistance(float distance)
    {
        if (TableIndex == -1)
        {
            return;
        }
        Table().SetFarPlane(TableIndex, distance);
    }

    public override void GetHorizontalFov(ref float fov)
    {
        if (TableIndex == -1)
        {
            return;
        }
        fov = Table()._entries[TableIndex].Fov;
    }

    public override void GetNearPlaneDistance(ref float distance)
    {
        if (TableIndex == -1)
        {
            return;
        }
        distance = Table()._entries[TableIndex].NearPlane;
    }

    public override void GetFarPlaneDistance(ref float distance)
    {
        if (TableIndex == -1)
        {
            return;
        }
        distance = Table()._entries[TableIndex].FarPlane;
    }

    internal const int MaxCameras = 256;

    internal const int LowestPriority = -256;

    public class CameraTableEntry
    {
        public void Reset()
        {
            Camera = null;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Orientation = Matrix3.Identity;
            Fov = 35.0f;
            NearPlane = 0.25f;
            FarPlane = 1000000.0f;
        }

        [AllowNull]
        public BaseCamera Camera { get => field ?? throw new InvalidOperationException("The script camera has no room camera."); set; }

        public Vector Position;

        public Matrix3 Orientation;

        public float Fov;

        public float NearPlane;

        public float FarPlane;
    }

    public class CameraTable
    {
        public CameraTable()
        {
            for (int entryIndex = 0; entryIndex < MaxCameras; entryIndex++)
            {
                _entries[entryIndex].Reset();
                Priority[entryIndex] = -1;
                MayBeActive[entryIndex] = false;
                Used[entryIndex] = false;
            }
            ActiveIndex = -1;
        }

        public int Add(int cameraPriority, BaseCamera? baseCamera, bool mayBeActive)
        {
            int entryIndex = 0;
            while (entryIndex < MaxCameras && Used[entryIndex])
            {
                entryIndex++;
            }
            if (entryIndex == MaxCameras)
            {
                return -1;
            }

            _entries[entryIndex].Reset();
            _entries[entryIndex].Camera = baseCamera;
            Priority[entryIndex] = cameraPriority;
            MayBeActive[entryIndex] = mayBeActive;
            Used[entryIndex] = true;

            int highest = ActiveIndex != -1 ? Priority[ActiveIndex] : LowestPriority;
            if (mayBeActive && cameraPriority > highest)
            {
                ActiveIndex = entryIndex;
            }
            return entryIndex;
        }

        public void Remove(int index)
        {
            bool wasActive = index == ActiveIndex;

            _entries[index].Reset();
            Priority[index] = -1;
            MayBeActive[index] = false;
            Used[index] = false;

            if (!wasActive)
            {
                return;
            }

            int highest = LowestPriority;
            int next = -1;
            for (int entryIndex = 0; entryIndex < MaxCameras; entryIndex++)
            {
                if (Used[entryIndex] && MayBeActive[entryIndex] && Priority[entryIndex] > highest)
                {
                    highest = Priority[entryIndex];
                    next = entryIndex;
                }
            }

            ActiveIndex = next;
            if (next != -1)
            {
                CameraTableEntry entry = _entries[next];
                RoomCamera.SetPosition(entry.Camera, entry.Position);
                RoomCamera.SetOrientation(entry.Camera, entry.Orientation);
                RoomCamera.SetFov(entry.Camera, entry.Fov);
                RoomCamera.SetZNear(entry.Camera, entry.NearPlane);
                RoomCamera.SetZFar(entry.Camera, entry.FarPlane);
            }
        }

        public void SetPosition(int index, in Vector position)
        {
            _entries[index].Position = position;
            if (index == ActiveIndex)
            {
                RoomCamera.SetPosition(_entries[index].Camera, position);
            }
        }

        public void SetOrientation(int index, in Matrix3 orientation)
        {
            _entries[index].Orientation = orientation;
            if (index == ActiveIndex)
            {
                RoomCamera.SetOrientation(_entries[index].Camera, orientation);
            }
        }

        public void SetFov(int index, float fov)
        {
            _entries[index].Fov = fov;
            if (index == ActiveIndex)
            {
                RoomCamera.SetFov(_entries[index].Camera, fov);
            }
        }

        public void SetNearPlane(int index, float nearPlane)
        {
            _entries[index].NearPlane = nearPlane;
            if (index == ActiveIndex)
            {
                RoomCamera.SetZNear(_entries[index].Camera, nearPlane);
            }
        }

        public void SetFarPlane(int index, float farPlane)
        {
            _entries[index].FarPlane = farPlane;
            if (index == ActiveIndex)
            {
                RoomCamera.SetZFar(_entries[index].Camera, farPlane);
            }
        }

        internal CameraTableEntry[] _entries = Arrays.New<CameraTableEntry>(MaxCameras);

        public int[] Priority = new int[MaxCameras];

        public bool[] MayBeActive = new bool[MaxCameras];

        public bool[] Used = new bool[MaxCameras];

        public int ActiveIndex;
    }

    internal static CameraTable? s_table;

    internal static CameraTable Table()
    {
        s_table ??= new CameraTable();
        return s_table;
    }
}
