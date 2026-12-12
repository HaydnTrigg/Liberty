namespace Liberty.Game.Content.Comms;

public abstract class GcsCopyableSequence : GcsSequence
{
    public abstract GcsCopyableSequence? CloneSequence();

    public virtual void CloneLines()
    {
        for (int index = 0; index < Lines.Count; index++)
        {
            Lines[index] = ((GcsCopyableLine)Lines[index]!).CloneLine();
        }
    }
}
