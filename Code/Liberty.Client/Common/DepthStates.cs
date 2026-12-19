using System;
using Liberty.Graphics;

namespace Liberty.Client.Common;

public struct DepthStates : IDisposable
{
    public DepthStates()
    {
    }

    public DepthStates(bool depthTest)
    {
        PreviousFunction = RenderHost.Pipeline.States.ZFunction;
        PreviousWrite = RenderHost.Pipeline.States.ZWriteEnable;
        if (depthTest)
        {
            RenderHost.Pipeline.States.ZFunction = CompareFunction.LessEqual;
            RenderHost.Pipeline.States.ZWriteEnable = false;
        }
        else
        {
            RenderHost.Pipeline.States.ZFunction = CompareFunction.Always;
            RenderHost.Pipeline.States.ZWriteEnable = true;
        }
    }

    public void Destruct()
    {
        RenderHost.Pipeline.States.ZFunction = PreviousFunction;
        RenderHost.Pipeline.States.ZWriteEnable = PreviousWrite;
    }

    public void Dispose() => Destruct();

    public CompareFunction PreviousFunction;
    public bool PreviousWrite;
}
