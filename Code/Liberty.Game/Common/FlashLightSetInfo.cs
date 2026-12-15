namespace Liberty.Game.Common;

public class FlashLightSetInfo
{
    public const int MaxLineLights = 64;

    public const int MaxPoints = 64;

    public Vector Color;
    public float Scale;
    public float Gap;
    public float Blink;
    public float EndPause;
    public int Kind;
    public string?[] Hardpoints = new string?[MaxPoints];
    public string?[] Setpoints = new string?[MaxPoints];
    public Csys[] Points = Arrays.New<Csys>(64);
    public int PointCount;
    public int LineLights;
    public int LightCount;
    public Csys[] LightCsys = Arrays.New<Csys>(64);

    public FlashLightSetInfo()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        Color = new Vector(1.0f, 1.0f, 1.0f);
        Scale = 2.0f;
        Gap = 0.1f;
        Blink = 0.2f;
        EndPause = 1.0f;
        Kind = 0;
        for (int pointIndex = 0; pointIndex < MaxPoints; pointIndex++)
        {
            Hardpoints[pointIndex] = null;
            Setpoints[pointIndex] = null;
            Points[pointIndex].SetIdentity();
        }
        PointCount = 0;
        LineLights = 0;
        LightCount = 0;
        foreach (Csys light in LightCsys)
        {
            light.SetIdentity();
        }
    }

    public void Destroy()
    {
        for (int pointIndex = 0; pointIndex < MaxPoints; pointIndex++)
        {
            HeapStrings.Free(ref Hardpoints[pointIndex]);
            HeapStrings.Free(ref Setpoints[pointIndex]);
        }
        Clear();
    }

    private void AddLightCsys(Csys csys)
    {
        LightCsys[LightCount].CopyFrom(csys);
        LightCount++;
    }

    public void Fixup(HardpointSummary summary, RoomData room)
    {
        Unfixup();
        for (int pointIndex = 0; pointIndex < PointCount; pointIndex++)
        {
            if (Hardpoints[pointIndex] != null)
            {
                global::Liberty.Engine.Scene.HardpointInfo? hardpointInfo = summary.GetInfoByName(Hardpoints[pointIndex]);
                if (hardpointInfo != null)
                {
                    int instance = summary.FindNameInstance(Hardpoints[pointIndex]);
                    Points[pointIndex].SetTransform(EngineHost.Engine.GetTransform(instance) * new Transform(hardpointInfo.Value.Orientation, hardpointInfo.Value.Point));
                }
                else
                {
                    GameLog.Error($"Cannot find hardpoint {Hardpoints[pointIndex]} in the ONE room object");
                }
            }
            if (Setpoints[pointIndex] != null)
            {
                SetpointInfo? setpoint = room.FindSetpoint(Setpoints[pointIndex], "");
                if (setpoint != null)
                {
                    Points[pointIndex].CopyFrom(setpoint.Csys);
                }
                else
                {
                    GameLog.Error($"Cannot find setpoint {Setpoints[pointIndex]}");
                }
            }
        }

        if (Kind == AtPoints)
        {
            for (int pointIndex = 0; pointIndex < PointCount; pointIndex++)
            {
                AddLightCsys(Points[pointIndex]);
            }
        }
        else if (Kind == AlongLine)
        {
            for (int lightIndex = 0; lightIndex < LineLights; lightIndex++)
            {
                float fraction = (float)lightIndex / (float)(LineLights - 1);
                AddLightCsys(Csys.Interpolate(Points[0], Points[1], fraction));
            }
        }
    }

    public void Unfixup()
    {
        LightCount = 0;
    }

    internal const int AtPoints = 1;

    internal const int AlongLine = 2;
}
