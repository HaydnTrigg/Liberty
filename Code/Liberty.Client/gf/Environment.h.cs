
namespace Liberty.Client;

public abstract partial class IInputEvent
{
    public abstract bool key_message(uint window, uint message, uint wParam, uint lParam);

    public abstract bool unknown04(uint window, uint message, uint wParam);

    public abstract bool mouse_move(uint window, uint wParam, uint lParam);

    public abstract bool mouse_button(uint window, uint message, uint wParam, uint lParam);

    public abstract bool mouse_wheel(uint window, uint wParam, uint lParam);

    public abstract void mouse_leave();

    public abstract void unknown18(uint unknown);

    public abstract int get_type();
}

public abstract partial class IEnvironment : IInputEvent
{
    public abstract void init();

    public abstract void shutdown();

    public abstract void unknown28();

    public abstract void refresh_view(uint width, uint height);

    public abstract bool enter(bool skip_arrival);

    public abstract void leave();

    public abstract int update(float dt);
}
