
namespace Liberty.Game.Content
{
    public abstract partial class IDLL
    {
        public abstract void handle_message(int message, object? data);

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();
    }
}

namespace Liberty.Game.Server
{
    public static partial class Pub
    {
    }
}
