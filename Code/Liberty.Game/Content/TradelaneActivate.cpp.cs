
namespace Liberty.Game.Content;

public partial class SpaceSupport
{
    public void deactivate_lane(ShipRequestMessage? request)
    {
        Pub.SpaceObj.Activate(request!.target, false, (int)request.ship);
    }

    public void request_lane(LaneRequestMessage? request)
    {
        ObjectType type = OBJ_NONE;
        Pub.SpaceObj.GetType(request!.target, ref type);

        int response = (int)DOCK;
        if ((type & OBJ_TRADELANE_RING) != 0)
        {
            MPlayer? player = FindPlayerByShip(request.ship);
            if (player != null)
            {
                int result = player.check_trade_lane(request.target, request.param);
                if (result == 1 || result == 2)
                {
                    response = (int)ACCESS_DENIED;
                }
            }

            if (response == (int)DOCK)
            {
                response = (int)PROCEED_DOCK;
                GcsDockEvent @event = new(GetSystemInfo(request.system), request.target, request.ship, response);
                ContentModule.Current.gcs_manager.handle(@event);
            }
        }

        Pub.SpaceObj.LaneResponse(request.ship, response);
        if (response == (int)PROCEED_DOCK)
        {
            Pub.SpaceObj.Activate(request.target, true, (int)request.ship);
        }
    }
}
