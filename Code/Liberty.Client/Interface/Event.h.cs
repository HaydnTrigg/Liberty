
namespace Liberty.Client;

public static partial class Event
{
    public partial interface Handler
    {
        bool handle(int @event);

        static void Destruct(Handler self)
        {
            KeyMap_RemoveHandler(self);
            self.remove_all();
            self.remove_cancel(0);
        }
    }
}
