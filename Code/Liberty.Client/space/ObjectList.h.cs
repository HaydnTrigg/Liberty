
namespace Liberty.Client;

public partial class ObjectList
{
    public void unlink(GameObject? @object)
    {
        if (@object != null)
        {
            if (@object.prev == null)
            {
                head = @object.next;
                if (head != null)
                {
                    head.prev = null;
                }
                else
                {
                    tail = null;
                }
            }
            else if (@object.next == null)
            {
                tail = @object.prev;
                if (tail != null)
                {
                    tail.next = null;
                }
            }
            else
            {
                @object.prev.next = @object.next;
                @object.next.prev = @object.prev;
            }
            @object.prev = null;
            @object.next = null;
            count--;
        }
    }

    public int count;
    public GameObject? head;
    public GameObject? tail;
}
