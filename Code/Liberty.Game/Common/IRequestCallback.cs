using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Common;

public interface IRequestCallback
{
    bool DockResponse(ShipRequest type, DockHostResponse response, int port) => false;

    bool FormationResponse(FormationRequestResult response) => false;
}
