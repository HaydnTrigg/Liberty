using System;

namespace Liberty.Physics;

public static unsafe partial class qhull
{
	private static boolT qh_new_qhull_firstcall = True;

	public static realT qh_joggle(double eps) =>
		double.Parse(qh_printf_g(eps, 0, -1, true), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);

	public static int qh_new_qhull(int numpoints, coordT* points, realT joggle)
	{
		int exitcode;

		if (qh_new_qhull_firstcall != 0)
		{
			qh_meminit();
			qh_new_qhull_firstcall = False;
		}
		qh_initqhull_start(joggle);
		exitcode = 0;
		try
		{
			qh_init_B(points, numpoints);
			qh_qhull();
		}
		catch (qh_longjmp jump) when (jump.env == qh.errexit)
		{
			exitcode = jump.value;
		}
		return exitcode;
	}

	public static void qh_errexit(int exitcode)
	{
		if (qh.ferr != null)
		{
		}
		longjmp(qh.errexit, exitcode);
	}

	public static void qh_user_memsizes()
	{
	}
}
