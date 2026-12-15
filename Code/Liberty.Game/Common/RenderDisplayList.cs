using System.Collections.Generic;

namespace Liberty.Game.Common;

public class RenderDisplayList
{
    public RenderDisplayList()
    {
    }

    protected virtual void Destruct()
    {
        foreach (RdlEntry entry in Nodes)
        {
            entry.Delete();
        }
    }

    public void Delete() => Destruct();

    public List<RdlEntry> Nodes = [];

    public void CopyFrom(RenderDisplayList other)
    {
        CopyNodes(other.Nodes);
    }

    public void CopyNodes(List<RdlEntry> others)
    {
        if (others != Nodes)
        {
            Nodes.Clear();
            foreach (RdlEntry entry in others)
            {
                Nodes.Add(entry.Clone());
            }
        }
    }

    public void Execute(TextRenderContext context, bool render)
    {
        foreach (RdlEntry entry in Nodes)
        {
            entry.RequiredNode.Execute(context, render);
        }
    }

    public void Update(float delta)
    {
        foreach (RdlEntry entry in Nodes)
        {
            entry.RequiredNode.Update(delta);
        }
    }

    public int GetElementCount()
    {
        int count = 0;
        foreach (RdlEntry entry in Nodes)
        {
            int size = 0;
            entry.RequiredNode.GetElementSize(ref size);
            count += size;
        }
        return count;
    }

    public bool GetElementPosition(TextRenderContext context, int element, ref float x, ref float y, ref float height)
    {
        int offset = 0;
        foreach (RdlEntry entry in Nodes)
        {
            int size = 0;
            entry.RequiredNode.GetElementSize(ref size);
            if (element < size)
            {
                entry.RequiredNode.GetElementPosition(element, context, ref offset);
                break;
            }
            entry.RequiredNode.Execute(context, false);
            element -= size;
        }
        x = context.GetPositionX() + offset;
        y = context.GetPositionY();
        height = context.GetCellHeight();
        return true;
    }
}
