using System;

namespace Liberty.Physics;

public static unsafe partial class qhull
{
	private static boolT qh_new_qhull_firstcall = True;

	public static int qh_new_qhull(int dim, int numpoints, coordT* points, boolT ismalloc, string qhull_cmd, FILE? outfile, FILE? errfile)
	{
		int exitcode, hulldim;
		boolT new_ismalloc;
		coordT* new_points;

		if (qh_new_qhull_firstcall != 0)
		{
			qh_meminit(errfile);
			qh_new_qhull_firstcall = False;
		}
		if (!qhull_cmd.StartsWith("qhull ", StringComparison.Ordinal))
		{
			ivp_message("qh_new_qhull: start qhull_cmd argument with \"qhull \"\n");
			throw ivp_fatal_error();
		}
		qh_initqhull_start(null, outfile, errfile);
		byte* command = stackalloc byte[qhull_cmd.Length + 1];
		for (int c = 0; c < qhull_cmd.Length; c++)
			command[c] = (byte)qhull_cmd[c];
		command[qhull_cmd.Length] = 0;
		exitcode = 0;
		try
		{
			qh.NOerrexit = False;
			qh_initflags(command);
			if (qh.DELAUNAY != 0)
				qh.PROJECTdelaunay = True;
			if (qh.HALFspace != 0)
			{
				hulldim = dim - 1;
				qh_setfeasible(hulldim);
				new_points = qh_sethalfspace_all(dim, numpoints, points, qh.feasible_point);
				new_ismalloc = True;
				if (ismalloc != 0)
					p_free(points);
			}
			else
			{
				hulldim = dim;
				new_points = points;
				new_ismalloc = ismalloc;
			}
			qh_init_B(new_points, numpoints, hulldim, new_ismalloc);
			qh_qhull();
		}
		catch (qh_longjmp jump) when (jump.env == qh.errexit)
		{
			exitcode = jump.value;
		}
		qh.NOerrexit = True;
		return exitcode;
	}

	public static void qh_errexit(int exitcode, facetT? facet, ridgeT? ridge)
	{
		if (qh.ferr != null)
		{
		}
		qh.NOerrexit = True;
		longjmp(qh.errexit, exitcode);
	}

	public static void qh_user_memsizes()
	{
	}
}
