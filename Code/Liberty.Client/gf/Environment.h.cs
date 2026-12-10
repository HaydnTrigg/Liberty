
namespace Liberty.Client;

public abstract partial class IEnvironment
{
    public abstract int get_type();

    public abstract void init();

    public abstract void shutdown();

    public abstract void refresh_view(uint width, uint height);

    public abstract bool enter(bool skip_arrival);

    public abstract void leave();

    public abstract int update(float dt);
}
