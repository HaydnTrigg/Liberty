using System;

namespace Liberty.Physics;

public static partial class ivu_types
{
}

public static partial class ivu_string
{
	public static void ivp_message(string message)
	{
		IvpLog.Info(message);
	}
}
