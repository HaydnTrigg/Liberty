global using static Liberty.Physics.qhull_io;

namespace Liberty.Physics;

public static unsafe partial class qhull_io
{

	public static void qh_setfeasible(int dim)
	{
		int tokcount = 0;
		byte* s;
		coordT* coords;
		coordT value;

		if ((s = qh.feasible_string) == null)
		{
			ivp_message("qhull input error: halfspace intersection needs a feasible point.\n" +
				"Either prepend the input with 1 point or use 'Hn,n,n'.  See manual.\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if ((qh.feasible_point = (pointT*)p_malloc((uint)(dim * sizeof(coordT)))) == null)
		{
			ivp_message("qhull error: insufficient memory for 'Hn,n,n'\n");
			qh_errexit(qh_ERRmem, null, null);
		}
		coords = qh.feasible_point;
		while (*s != 0)
		{
			value = qh_strtod(s, &s);
			if (++tokcount > dim)
			{
				ivp_message($"qhull input warning: more coordinates for 'H{qhull_global_cxx.qh_cstring(qh.feasible_string)}' than dimension {dim}\n");
				break;
			}
			*(coords++) = value;
			if (*s != 0)
				s++;
		}
		while (++tokcount <= dim)
			*(coords++) = 0.0;
	}
}
