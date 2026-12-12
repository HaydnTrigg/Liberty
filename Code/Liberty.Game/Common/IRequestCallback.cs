namespace Liberty.Game.Common;

public interface IRequestCallback
{
    bool Response(uint type, uint response, uint argument);
}
