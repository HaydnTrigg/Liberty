using System;

namespace Liberty.Physics;

public static partial class ivu_types
{
	public static string p_strdup(string s)
	{
		return s;
	}
}

public static partial class ivu_string
{
	public static void ivp_message(string message)
	{
		IvpLog.Info(message);
	}

	public static int p_strlen(string s)
	{
		if (s == null || s.Length == 0) return 0;
		return s.Length;
	}

	public static int p_strcmp(string s1, string s2)
	{
		if (s1 == null)
		{
			if (s2 == null) return 0;
			return 1;
		}
		if (s2 == null) return -1;
		return Math.Sign(string.CompareOrdinal(s1, s2));
	}
}
