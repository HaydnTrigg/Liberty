using System;

using static Liberty.Physics.qhull_global_cxx;

namespace Liberty.Physics;

internal static unsafe class qhull_global_cxx
{
	internal static string qh_cstring(byte* s, int max = int.MaxValue)
	{
		int n = 0;
		while (n < max && s[n] != 0)
			n++;
		char[] chars = new char[n];
		for (int k = 0; k < n; k++)
			chars[k] = (char)s[k];
		return new string(chars);
	}

	internal static int toupper(byte c) => (c >= 'a' && c <= 'z') ? c - ('a' - 'A') : c;

	internal static boolT qh_boolT(bool b) => b ? True : False;

	internal static string strncat(string dest, string src, int count) =>
		dest + (src.Length <= count ? src : src.Substring(0, count));
}

public static unsafe partial class qhull_a
{
	public static void qh_appendprint(qh_PRINT format)
	{
		int i;

		for (i = 0; i < (int)qh_PRINTEND; i++)
		{
			if (qh.PRINTout[i] == format)
				break;
			if (qh.PRINTout[i] == qh_PRINTnone)
			{
				qh.PRINTout[i] = format;
				break;
			}
		}
	}

	public static void qh_freebuild(boolT allmem)
	{
		facetT? facet;
		vertexT? vertex;
		ridgeT? ridge;
		int ridgep;

		if (qh.del_vertices != null)
			qh_settruncate(qh.del_vertices, 0);
		if (allmem != 0)
		{
			qh_clearcenters(qh_ASnone);
			while ((vertex = qh.vertex_list) != null)
			{
				if (vertex.next != null)
					qh_delvertex(vertex);
				else
				{
					qh.newvertex_list = qh.vertex_list = null;
				}
			}
		}
		else if (qh.VERTEXneighbors != 0)
		{
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				qh_setfreelong(ref vertex.neighbors);
		}
		qh.VERTEXneighbors = False;
		qh.GOODclosest = null;
		if (allmem != 0)
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
					ridge.seen = False;
			}
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.visible != 0)
				{
					ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
					{
						if (otherfacet_(ridge, facet)!.visible == 0)
							ridge.seen = True;
					}
				}
			}
			while ((facet = qh.facet_list) != null)
			{
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				{
					if (ridge.seen != 0)
					{
						qh_setfree(ref ridge.vertices);
					}
					else
						ridge.seen = True;
				}
				qh_setfree(ref facet.outsideset);
				qh_setfree(ref facet.coplanarset);
				qh_setfree(ref facet.neighbors);
				qh_setfree(ref facet.ridges);
				qh_setfree(ref facet.vertices);
				if (facet.next != null)
					qh_delfacet(facet);
				else
				{
					qh.visible_list = qh.newfacet_list = qh.facet_list = null;
				}
			}
		}
		else
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				qh_setfreelong(ref facet.outsideset);
				qh_setfreelong(ref facet.coplanarset);
				if (facet.simplicial == 0)
				{
					qh_setfreelong(ref facet.neighbors);
					qh_setfreelong(ref facet.ridges);
					qh_setfreelong(ref facet.vertices);
				}
			}
		}
		qh_setfree(ref qh.hash_table);
		qh_memfree(qh.interior_point, qh.normal_size);
		qh.interior_point = null;
		qh.facet_mergeset = null;
		qh.degen_mergeset = null;
		qh_settempfree_all();
	}

	public static void qh_option(string option, int? i, realT? r)
	{
		string buf;
		int len, maxlen;

		buf = "  " + option;
		if (i != null)
			buf += " " + i.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
		if (r != null)
			buf += " " + qh_printf_g(r.Value, 2, 2);
		len = buf.Length;
		qh.qhull_optionlen += len;
		maxlen = 512  - len - 1;
		if ((maxlen) < (0)) (maxlen) = (0);
		if (qh.qhull_optionlen >= 80 && maxlen > 0)
		{
			qh.qhull_optionlen = len;
			qh.qhull_options = strncat(qh.qhull_options, "\n", maxlen--);
		}
		qh.qhull_options = strncat(qh.qhull_options, buf, maxlen);
	}

	public static double qh_strtod(byte* s, byte** endp)
	{
		double result;

		result = strtod(s, endp);
		if (s < (*endp) && (*endp)[-1] == ' ')
			(*endp)--;
		return result;
	}

	public static int qh_strtol(byte* s, byte** endp)
	{
		int result;

		result = (int)strtol(s, endp, 10);
		if (s < (*endp) && (*endp)[-1] == ' ')
			(*endp)--;
		return result;
	}
}

public static unsafe partial class qhull
{

	public static void qh_freebuffers()
	{
		qh_memfree(qh.NEARzero, qh.hull_dim * sizeof(realT));
		qh_memfree(qh.lower_threshold, (qh.input_dim + 1) * sizeof(realT));
		qh_memfree(qh.upper_threshold, (qh.input_dim + 1) * sizeof(realT));
		qh_memfree(qh.lower_bound, (qh.input_dim + 1) * sizeof(realT));
		qh_memfree(qh.upper_bound, (qh.input_dim + 1) * sizeof(realT));
		qh_memfree(qh.gm_matrix, (qh.hull_dim + 1) * qh.hull_dim * sizeof(coordT));
		qh_memfree(qh.gm_row, (qh.hull_dim + 1) * sizeof(coordT*));
		qh.NEARzero = qh.lower_threshold = qh.upper_threshold = null;
		qh.lower_bound = qh.upper_bound = null;
		qh.gm_matrix = null;
		qh.gm_row = null;
		qh_setfree(ref qh.other_points);
		qh_setfree(ref qh.del_vertices);
		qh_setfree(ref qh.searchset);
		if (qh.line != null)
		{ p_free(qh.line); qh.line = null; }
		if (qh.half_space != null)
		{ p_free(qh.half_space); qh.half_space = null; }
		if (qh.temp_malloc != null)
		{ p_free(qh.temp_malloc); qh.temp_malloc = null; }
		if (qh.feasible_point != null)
		{ p_free(qh.feasible_point); qh.feasible_point = null; }
		if (qh.feasible_string != null)
		{ p_free(qh.feasible_string); qh.feasible_string = null; }
		qh.line = qh.feasible_string = null;
		qh.half_space = qh.feasible_point = qh.temp_malloc = null;
		if (qh.first_point != null && qh.POINTSmalloc != 0)
		{
			{ p_free(qh.first_point); qh.first_point = null; }
			qh.first_point = null;
		}
		if (qh.input_points != null && qh.input_malloc != 0)
		{
			{ p_free(qh.input_points); qh.input_points = null; }
			qh.input_points = null;
		}
	}

	public static void qh_freeqhull(boolT allmem)
	{
		qh.NOerrexit = True;
		qh_freebuild(allmem);
		qh_freebuffers();
		qh_freestatistics();
		qh_qh = new qhT();
		qh.NOerrexit = True;
	}

	public static void qh_init_B(coordT* points, int numpoints, int dim, boolT ismalloc)
	{
		qh_initqhull_globals(points, numpoints, dim, ismalloc);
		if (qhmem.LASTsize == 0)
			qh_initqhull_mem();
		qh_initqhull_buffers();
		{
			string qhull_command = qh.qhull_command;
			byte* command = stackalloc byte[qhull_command.Length + 1];
			for (int c = 0; c < qhull_command.Length; c++)
				command[c] = (byte)qhull_command[c];
			command[qhull_command.Length] = 0;
			qh_initthresholds(command);
		}
		if (qh.PROJECTinput != 0 || (qh.DELAUNAY != 0 && qh.PROJECTdelaunay != 0))
			qh_projectinput();
		if (qh.SCALEinput != 0)
			qh_scaleinput();
		if (qh.ROTATErandom >= 0)
		{
			qh_randommatrix(qh.gm_matrix, qh.hull_dim, qh.gm_row);
			if (qh.DELAUNAY != 0)
			{
				int k, lastk = qh.hull_dim - 1;
				for (k = 0; k < lastk; k++)
				{
					qh.gm_row[k][lastk] = 0.0;
					qh.gm_row[lastk][k] = 0.0;
				}
				qh.gm_row[lastk][lastk] = 1.0;
			}
			qh_gram_schmidt(qh.hull_dim, qh.gm_row);
			qh_rotateinput(qh.gm_row);
		}
	}

	public static void qh_initflags(byte* command)
	{
		int k, i, lastproject;
		byte* s = command, t, prev_s, start;
		byte key;
		boolT isgeom = False, wasproject;
		realT r;
		byte* filename = stackalloc byte[500];

		{
			qh.qhull_command = "";
			qh.qhull_command = strncat(qh.qhull_command, qh_cstring(command), 256 );
		}
		while (*s != 0 && !isspace(*s))
			s++;
		while (*s != 0)
		{
			while (*s != 0 && isspace(*s))
				s++;
			if (*s == '-')
				s++;
			if (*s == 0)
				break;
			prev_s = s;
			switch ((char)*s++)
			{
				case 'd':
					qh_option("delaunay", null, null);
					qh.DELAUNAY = True;
					break;
				case 'f':
					qh_option("facets", null, null);
					qh_appendprint(qh_PRINTfacets);
					break;
				case 'i':
					qh_option("incidence", null, null);
					qh_appendprint(qh_PRINTincidences);
					break;
				case 'm':
					qh_option("mathematica", null, null);
					qh_appendprint(qh_PRINTmathematica);
					break;
				case 'n':
					qh_option("normals", null, null);
					qh_appendprint(qh_PRINTnormals);
					break;
				case 'o':
					qh_option("offFile", null, null);
					qh_appendprint(qh_PRINToff);
					break;
				case 'p':
					qh_option("points", null, null);
					qh_appendprint(qh_PRINTpoints);
					break;
				case 's':
					qh_option("summary", null, null);
					qh.PRINTsummary = True;
					break;
				case 'v':
					qh_option("voronoi", null, null);
					qh.VORONOI = True;
					qh.DELAUNAY = True;
					break;
				case 'A':
					if (!isdigit(*s) && *s != '.' && *s != '-')
					{
					}
					else
					{
						if (*s == '-')
						{
							qh.premerge_cos = -qh_strtod(s, &s);
							qh_option("Angle-premerge-", null, qh.premerge_cos);
							qh.PREmerge = True;
						}
						else
						{
							qh.postmerge_cos = qh_strtod(s, &s);
							qh_option("Angle-postmerge", null, qh.postmerge_cos);
							qh.POSTmerge = True;
						}
						qh.MERGING = True;
					}
					break;
				case 'C':
					if (!isdigit(*s) && *s != '.' && *s != '-')
					{
					}
					else
					{
						if (*s == '-')
						{
							qh.premerge_centrum = -qh_strtod(s, &s);
							qh_option("Centrum-premerge-", null, qh.premerge_centrum);
							qh.PREmerge = True;
						}
						else
						{
							qh.postmerge_centrum = qh_strtod(s, &s);
							qh_option("Centrum-postmerge", null, qh.postmerge_centrum);
							qh.POSTmerge = True;
						}
						qh.MERGING = True;
					}
					break;
				case 'E':
					if (*s == '-')
					{
					}
					else if (!isdigit(*s))
					{
					}
					else
					{
						qh.DISTround = qh_strtod(s, &s);
						qh_option("Distance-roundoff", null, qh.DISTround);
						qh.SETroundoff = True;
					}
					break;
				case 'H':
					start = s;
					qh.HALFspace = True;
					qh_strtod(s, &t);
					while (t > s)
					{
						if (*t != 0 && !isspace(*t))
						{
							if (*t == ',')
								t++;
							else
								ivp_message("qhull warning: origin for Halfspace intersection should be 'Hn,n,n,...'\n");
						}
						s = t;
						qh_strtod(s, &t);
					}
					if (start < t)
					{
						if ((qh.feasible_string = (byte*)p_calloc((int)(t - start + 1), 1)) == null)
						{
							qh_errexit(qh_ERRmem, null, null);
						}
						Buffer.MemoryCopy(start, qh.feasible_string, t - start, t - start);
						qh_option("Halfspace-about", null, null);
						qh_option(qh_cstring(qh.feasible_string), null, null);
					}
					else
						qh_option("Halfspace", null, null);
					break;
				case 'R':
					if (!isdigit(*s))
					{
					}
					else
					{
						qh.RANDOMfactor = qh_strtod(s, &s);
						qh_option("Random_perturb", null, qh.RANDOMfactor);
						qh.RANDOMdist = True;
					}
					break;
				case 'V':
					if (!isdigit(*s) && *s != '-')
					{
					}
					else
					{
						qh.MINvisible = qh_strtod(s, &s);
						qh_option("Visible", null, qh.MINvisible);
					}
					break;
				case 'U':
					if (!isdigit(*s) && *s != '-')
					{
					}
					else
					{
						qh.MAXcoplanar = qh_strtod(s, &s);
						qh_option("U-coplanar", null, qh.MAXcoplanar);
					}
					break;
				case 'W':
					if (*s == '-')
					{
					}
					else if (!isdigit(*s))
					{
					}
					else
					{
						qh.MINoutside = qh_strtod(s, &s);
						qh_option("W-outside", null, qh.MINoutside);
						qh.APPROXhull = True;
					}
					break;
				case 'F':
					while (*s != 0 && !isspace(*s))
					{
						switch ((char)*s++)
						{
							case 'a':
								qh_option("Farea", null, null);
								qh_appendprint(qh_PRINTarea);
								qh.GETarea = True;
								break;
							case 'A':
								qh_option("FArea-total", null, null);
								qh.GETarea = True;
								break;
							case 'c':
								qh_option("Fcoplanars", null, null);
								qh_appendprint(qh_PRINTcoplanars);
								break;
							case 'C':
								qh_option("FCentrums", null, null);
								qh_appendprint(qh_PRINTcentrums);
								break;
							case 'd':
								qh_option("Fd-cdd-in", null, null);
								qh.CDDinput = True;
								break;
							case 'D':
								qh_option("FD-cdd-out", null, null);
								qh.CDDoutput = True;
								break;
							case 'F':
								qh_option("FFacets-xridge", null, null);
								qh_appendprint(qh_PRINTfacets_xridge);
								break;
							case 'i':
								qh_option("Finner", null, null);
								qh_appendprint(qh_PRINTinner);
								break;
							case 'I':
								qh_option("FIds", null, null);
								qh_appendprint(qh_PRINTids);
								break;
							case 'm':
								qh_option("Fmerges", null, null);
								qh_appendprint(qh_PRINTmerges);
								break;
							case 'n':
								qh_option("Fneighbors", null, null);
								qh_appendprint(qh_PRINTneighbors);
								break;
							case 'N':
								qh_option("FNeighbors-vertex", null, null);
								qh_appendprint(qh_PRINTvneighbors);
								break;
							case 'o':
								qh_option("Fouter", null, null);
								qh_appendprint(qh_PRINTouter);
								break;
							case 'O':
								if (qh.PRINToptions1st != 0)
								{
									qh_option("FOptions", null, null);
									qh_appendprint(qh_PRINToptions);
								}
								else
									qh.PRINToptions1st = True;
								break;
							case 'p':
								qh_option("Fpoint-intersect", null, null);
								qh_appendprint(qh_PRINTpointintersect);
								break;
							case 'P':
								qh_option("FPoint-nearest", null, null);
								qh_appendprint(qh_PRINTpointnearest);
								break;
							case 'Q':
								qh_option("FQhull", null, null);
								qh_appendprint(qh_PRINTqhull);
								break;
							case 's':
								qh_option("Fsummary", null, null);
								qh_appendprint(qh_PRINTsummary);
								break;
							case 'S':
								qh_option("FSize", null, null);
								qh_appendprint(qh_PRINTsize);
								qh.GETarea = True;
								break;
							case 't':
								qh_option("Ftriangles", null, null);
								qh_appendprint(qh_PRINTtriangles);
								break;
							case 'v':
								qh_appendprint(qh_PRINTvertices);
								break;
							case 'V':
								qh_option("FVertex-average", null, null);
								qh_appendprint(qh_PRINTaverage);
								break;
							case 'x':
								qh_option("Fxtremes", null, null);
								qh_appendprint(qh_PRINTextremes);
								break;
							default:
								s--;
								ivp_message($"qhull warning: unknown 'F' output option {(char)s[0]}, rest ignored\n");
								while (*++s != 0 && !isspace(*s)) { }
								break;
						}
					}
					break;
				case 'G':
					isgeom = True;
					qh_appendprint(qh_PRINTgeom);
					while (*s != 0 && !isspace(*s))
					{
						switch ((char)*s++)
						{
							case 'a':
								qh_option("Gall-points", null, null);
								qh.PRINTdots = True;
								break;
							case 'c':
								qh_option("Gcentrums", null, null);
								qh.PRINTcentrums = True;
								break;
							case 'h':
								qh_option("Gintersections", null, null);
								qh.DOintersections = True;
								break;
							case 'i':
								qh_option("Ginner", null, null);
								qh.PRINTinner = True;
								break;
							case 'n':
								qh_option("Gno-planes", null, null);
								qh.PRINTnoplanes = True;
								break;
							case 'o':
								qh_option("Gouter", null, null);
								qh.PRINTouter = True;
								break;
							case 'p':
								qh_option("Gpoints", null, null);
								qh.PRINTcoplanar = True;
								break;
							case 'r':
								qh_option("Gridges", null, null);
								qh.PRINTridges = True;
								break;
							case 't':
								qh_option("Gtransparent", null, null);
								qh.PRINTtransparent = True;
								break;
							case 'v':
								qh_option("Gvertices", null, null);
								qh.PRINTspheres = True;
								break;
							case 'D':
								if (!isdigit(*s))
									ivp_message("qhull input error: missing dimension for option 'GDn'\n");
								else
								{
									if (qh.DROPdim >= 0)
										ivp_message($"qhull warning: can only drop one dimension.  Previous 'GD{qh.DROPdim}' ignored\n");
									qh.DROPdim = qh_strtol(s, &s);
									qh_option("GDrop-dim", qh.DROPdim, null);
								}
								break;
							default:
								s--;
								ivp_message($"qhull warning: unknown 'G' print option {(char)s[0]}, rest ignored\n");
								while (*++s != 0 && !isspace(*s)) { }
								break;
						}
					}
					break;
				case 'P':
					while (*s != 0 && !isspace(*s))
					{
						switch ((char)*s++)
						{
							case 'd':
							case 'D':
								key = s[-1];
								i = qh_strtol(s, &s);
								r = 0;
								if (*s == ':')
								{
									s++;
									r = qh_strtod(s, &s);
								}
								if (key == 'd')
									qh_option("Pdrop-facets-dim-less", i, r);
								else
									qh_option("PDrop-facets-dim-more", i, r);
								break;
							case 'g':
								qh_option("Pgood-facets", null, null);
								qh.PRINTgood = True;
								break;
							case 'G':
								qh_option("PGood-facet-neighbors", null, null);
								qh.PRINTneighbors = True;
								break;
							case 'o':
								qh_option("Poutput-forced", null, null);
								qh.FORCEoutput = True;
								break;
							case 'p':
								qh_option("Pprecision-ignore", null, null);
								qh.PRINTprecision = False;
								break;
							case 'A':
								if (!isdigit(*s))
									ivp_message("qhull input error: missing facet count for keep area option 'PAn'\n");
								else
								{
									qh.KEEParea = qh_strtol(s, &s);
									qh_option("PArea-keep", qh.KEEParea, null);
									qh.GETarea = True;
								}
								break;
							case 'F':
								if (!isdigit(*s))
									ivp_message("qhull input error: missing facet area for option 'PFn'\n");
								else
								{
									qh.KEEPminArea = qh_strtod(s, &s);
									qh_option("PFacet-area-keep", null, qh.KEEPminArea);
									qh.GETarea = True;
								}
								break;
							case 'M':
								if (!isdigit(*s))
									ivp_message("qhull input error: missing merge count for option 'PMn'\n");
								else
								{
									qh.KEEPmerge = qh_strtol(s, &s);
									qh_option("PMerge-keep", qh.KEEPmerge, null);
								}
								break;
							default:
								s--;
								ivp_message($"qhull warning: unknown 'P' print option {(char)s[0]}, rest ignored\n");
								while (*++s != 0 && !isspace(*s)) { }
								break;
						}
					}
					break;
				case 'Q':
					lastproject = -1;
					while (*s != 0 && !isspace(*s))
					{
						switch ((char)*s++)
						{
							case 'b':
							case 'B':
								key = s[-1];
								if (key == 'b' && *s == 'B')
								{
									s++;
									r = qh_DEFAULTbox;
									qh.SCALEinput = True;
									qh_option("QbBound-unit-box", null, r);
									break;
								}
								if (key == 'b' && *s == 'b')
								{
									s++;
									qh.SCALElast = True;
									qh_option("Qbbound-last", null, null);
									break;
								}
								k = qh_strtol(s, &s);
								r = 0.0;
								wasproject = False;
								if (*s == ':')
								{
									s++;
									if ((r = qh_strtod(s, &s)) == 0.0)
									{
										t = s;
										while (*t != 0 && !isspace(*t))
										{
											if (toupper(*t++) == 'B'
											 && k == qh_strtol(t, &t)
											 && *t++ == ':'
											 && qh_strtod(t, &t) == 0.0)
											{
												qh.PROJECTinput++;
												qh_option("Qb-project-dim", k, null);
												wasproject = True;
												lastproject = k;
												break;
											}
										}
									}
								}
								if (wasproject == 0)
								{
									if (lastproject == k && r == 0.0)
										lastproject = -1;
									else if (key == 'b')
									{
										qh.SCALEinput = True;
										if (r == 0.0)
											r = -qh_DEFAULTbox;
										qh_option("Qbound-dim-low", k, r);
									}
									else
									{
										qh.SCALEinput = True;
										if (r == 0.0)
											r = qh_DEFAULTbox;
										qh_option("QBound-dim-high", k, r);
									}
								}
								break;
							case 'c':
								qh_option("Qcoplanar-keep", null, null);
								qh.KEEPcoplanar = True;
								break;
							case 'f':
								qh_option("Qfurthest-outside", null, null);
								qh.BESToutside = True;
								break;
							case 'g':
								qh_option("Qgood-facets-only", null, null);
								qh.ONLYgood = True;
								break;
							case 'i':
								qh_option("Qinterior-keep", null, null);
								qh.KEEPinside = True;
								break;
							case 'm':
								qh_option("Qmax-outside-only", null, null);
								qh.ONLYmax = True;
								break;
							case 'r':
								qh_option("Qrandom-outside", null, null);
								qh.RANDOMoutside = True;
								break;
							case 's':
								qh_option("Qsearch-initial-simplex", null, null);
								qh.ALLpoints = True;
								break;
							case 'u':
								qh_option("QupperDelaunay", null, null);
								qh.UPPERdelaunay = True;
								break;
							case 'v':
								qh_option("Qvertex-neighbors-convex", null, null);
								qh.TESTvneighbors = True;
								break;
							case 'x':
								qh_option("Qxact-merge", null, null);
								qh.MERGEexact = True;
								qh.MERGING = True;
								break;
							case 'z':
								qh_option("Qz-infinity-point", null, null);
								qh.ATinfinity = True;
								break;
							case '0':
								qh_option("Q0-no-premerge", null, null);
								qh.NOpremerge = True;
								break;
							case '1':
								qh_option("Q1-no-angle-sort", null, null);
								qh.ANGLEmerge = False;
								goto LABELcheckdigit;
							case '2':
								qh_option("Q2-no-merge-independent", null, null);
								qh.MERGEindependent = False;
								goto LABELcheckdigit;
							case '3':
								qh_option("Q3-no-merge-vertices", null, null);
								qh.MERGEvertices = False;
							LABELcheckdigit:
								if (isdigit(*s))
									ivp_message($"qhull warning: can not follow '1', '2', or '3' with a digit.  '{(char)*s++}' skipped.\n");
								break;
							case '4':
								qh_option("Q4-avoid-old-into-new", null, null);
								qh.AVOIDold = True;
								break;
							case '5':
								qh_option("Q5-no-check-outer", null, null);
								qh.SKIPcheckmax = True;
								break;
							case '6':
								qh_option("Q6-no-concave-merge", null, null);
								qh.SKIPconvex = True;
								break;
							case '7':
								qh_option("Q7-no-breadth-first", null, null);
								qh.VIRTUALmemory = True;
								break;
							case '8':
								qh_option("Q8-no-near-inside", null, null);
								qh.NOnearinside = True;
								break;
							case '9':
								qh_option("Q9-pick-furthest", null, null);
								qh.PICKfurthest = True;
								break;
							case 'G':
								i = qh_strtol(s, &t);
								if (qh.GOODpoint != 0)
									ivp_message("qhull warning: good point already defined for option 'QGn'.  Ignored\n");
								else if (s == t)
									ivp_message("qhull warning: missing good point id for option 'QGn'.  Ignored\n");
								else if (i < 0 || *s == '-')
								{
									qh.GOODpoint = i - 1;
									qh_option("QGood-if-dont-see-point", i, null);
								}
								else
								{
									qh.GOODpoint = i + 1;
									qh_option("QGood-if-see-point", i, null);
								}
								s = t;
								break;
							case 'J':
								if (!isdigit(*s) && *s != '-')
									qh.JOGGLEmax = 0.0;
								else
								{
									qh.JOGGLEmax = (realT)qh_strtod(s, &s);
									qh_option("QJoggle", null, qh.JOGGLEmax);
								}
								break;
							case 'R':
								if (!isdigit(*s) && *s != '-')
									ivp_message("qhull warning: missing random seed for option 'QRn'.  Ignored\n");
								else
								{
									qh.ROTATErandom = i = qh_strtol(s, &s);
									if (i > 0)
										qh_option("QRotate-id", i, null);
									else if (i < -1)
										qh_option("QRandom-seed", i, null);
								}
								break;
							case 'V':
								i = qh_strtol(s, &t);
								if (qh.GOODvertex != 0)
									ivp_message("qhull warning: good vertex already defined for option 'QVn'.  Ignored\n");
								else if (s == t)
									ivp_message("qhull warning: no good point id given for option 'QVn'.  Ignored\n");
								else if (i < 0)
								{
									qh.GOODvertex = i - 1;
									qh_option("QV-good-facets-not-point", i, null);
								}
								else
								{
									qh_option("QV-good-facets-point", i, null);
									qh.GOODvertex = i + 1;
								}
								s = t;
								break;
							default:
								s--;
								ivp_message($"qhull warning: unknown 'Q' qhull option {(char)s[0]}, rest ignored\n");
								while (*++s != 0 && !isspace(*s)) { }
								break;
						}
					}
					break;
				case 'T':
					while (*s != 0 && !isspace(*s))
					{
						if (isdigit(*s) || *s == '-')
							qh.IStracing = qh_strtol(s, &s);
						else switch ((char)*s++)
						{
							case 'c':
								qh_option("Tcheck-frequently", null, null);
								qh.CHECKfrequently = True;
								break;
							case 's':
								qh_option("Tstatistics", null, null);
								qh.PRINTstatistics = True;
								break;
							case 'v':
								qh_option("Tverify", null, null);
								qh.VERIFYoutput = True;
								break;
							case 'z':
								if (qh.fout == null)
									ivp_message("qhull warning: output file undefined (stdout).  Option 'Tz' ignored.\n");
								else
								{
									qh_option("Tz-stdout", null, null);
									qh.ferr = qh.fout;
									qhmem.ferr = qh.fout;
								}
								break;
							case 'C':
								if (!isdigit(*s))
									ivp_message("qhull warning: missing point id for cone for trace option 'TCn'.  Ignored\n");
								else
								{
									i = qh_strtol(s, &s);
									qh_option("TCone-stop", i, null);
									qh.STOPcone = i + 1;
								}
								break;
							case 'F':
								if (!isdigit(*s))
									ivp_message("qhull warning: missing frequency count for trace option 'TFn'.  Ignored\n");
								else
								{
									qh.REPORTfreq = qh_strtol(s, &s);
									qh_option("TFacet-log", qh.REPORTfreq, null);
									qh.REPORTfreq2 = qh.REPORTfreq / 2;
								}
								break;
							case 'O':
								if (s[0] != ' ' || s[1] == '\"' || isspace(s[1]))
								{
									s++;
									ivp_message("qhull warning: option 'TO' mistyped.\nUse 'TO', one space, file name, and space or end-of-line.\nThe file name may be enclosed in single quotes.\nDo not use double quotes.  Option 'FO' ignored.\n");
								}
								else
								{
									byte* t1 = filename;
									boolT isquote = False;

									s++;
									if (*s == '\'')
									{
										isquote = True;
										s++;
									}
									while (*s != 0)
									{
										if (t1 - filename >= (int)(500  - 2))
										{
											ivp_message("qhull error: filename for 'TO' too long.\n");
											qh_errexit(qh_ERRinput, null, null);
										}
										if (isquote != 0)
										{
											if (*s == '\'')
											{
												s++;
												isquote = False;
												break;
											}
										}
										else if (isspace(*s))
											break;
										*(t1++) = *s++;
									}
									*t1 = 0;
									if (isquote != 0)
										ivp_message("qhull error: missing end quote for option 'TO'.  Rest of line ignored.\n");
									else
									{
										qh_option("TOutput-file", null, null);
										qh_option(qh_cstring(filename), null, null);
									}
								}
								break;
							case 'P':
								if (!isdigit(*s))
									ivp_message("qhull warning: missing point id for trace option 'TPn'.  Ignored\n");
								else
								{
									qh.TRACEpoint = qh_strtol(s, &s);
									qh_option("Trace-point", qh.TRACEpoint, null);
								}
								break;
							case 'M':
								if (!isdigit(*s))
									ivp_message("qhull warning: missing merge id for trace option 'TMn'.  Ignored\n");
								else
								{
									qh.TRACEmerge = qh_strtol(s, &s);
									qh_option("Trace-merge", qh.TRACEmerge, null);
								}
								break;
							case 'R':
								if (!isdigit(*s))
									ivp_message("qhull warning: missing rerun count for trace option 'TRn'.  Ignored\n");
								else
								{
									qh.RERUN = qh_strtol(s, &s);
									qh_option("TRerun", qh.RERUN, null);
								}
								break;
							case 'V':
								i = qh_strtol(s, &t);
								if (s == t)
									ivp_message("qhull warning: missing furthest point id for trace option 'TVn'.  Ignored\n");
								else if (i < 0)
								{
									qh.STOPpoint = i - 1;
									qh_option("TV-stop-before-point", i, null);
								}
								else
								{
									qh.STOPpoint = i + 1;
									qh_option("TV-stop-after-point", i, null);
								}
								s = t;
								break;
							case 'W':
								if (!isdigit(*s))
									ivp_message("qhull warning: missing max width for trace option 'TWn'.  Ignored\n");
								else
								{
									qh.TRACEdist = (realT)qh_strtod(s, &s);
									qh_option("TWide-trace", null, qh.TRACEdist);
								}
								break;
							default:
								s--;
								ivp_message($"qhull warning: unknown 'T' trace option {(char)s[0]}, rest ignored\n");
								while (*++s != 0 && !isspace(*s)) { }
								break;
						}
					}
					break;
				default:
					ivp_message($"qhull warning: unknown flag {(char)s[-1]} ({(int)s[-1]:x})\n");
					break;
			}
			if (s - 1 == prev_s && *s != 0 && !isspace(*s))
			{
				ivp_message($"qhull warning: missing space after flag {(char)*prev_s} ({(int)*prev_s:x}); reserved for menu. Skipped.\n");
				while (*s != 0 && !isspace(*s))
					s++;
			}
		}
		if (isgeom != 0 && qh.FORCEoutput == 0 && qh.PRINTout[1] != qh_PRINTnone)
			ivp_message("qhull warning: additional output formats are not compatible with Geomview\n");
	}

	public static void qh_initqhull_buffers()
	{
		int k;

		qh.TEMPsize = (int)(((nuint)qhmem.LASTsize - (nuint)sizeof_setT) / (nuint)SETelemsize);
		if (qh.TEMPsize <= 0 || qh.TEMPsize > qhmem.LASTsize)
			qh.TEMPsize = 8;
		qh.other_points = qh_setnew(qh.TEMPsize);
		qh.del_vertices = qh_setnew(qh.TEMPsize);
		qh.searchset = qh_setnew(qh.TEMPsize);
		qh.NEARzero = (realT*)qh_memalloc(qh.hull_dim * sizeof(realT));
		qh.lower_threshold = (realT*)qh_memalloc((qh.input_dim + 1) * sizeof(realT));
		qh.upper_threshold = (realT*)qh_memalloc((qh.input_dim + 1) * sizeof(realT));
		qh.lower_bound = (realT*)qh_memalloc((qh.input_dim + 1) * sizeof(realT));
		qh.upper_bound = (realT*)qh_memalloc((qh.input_dim + 1) * sizeof(realT));
		for (k = qh.input_dim + 1; k-- != 0;)
		{
			qh.lower_threshold[k] = -REALmax;
			qh.upper_threshold[k] = REALmax;
			qh.lower_bound[k] = -REALmax;
			qh.upper_bound[k] = REALmax;
		}
		qh.gm_matrix = (coordT*)qh_memalloc((qh.hull_dim + 1) * qh.hull_dim * sizeof(coordT));
		qh.gm_row = (coordT**)qh_memalloc((qh.hull_dim + 1) * sizeof(coordT*));
	}

	public static void qh_initqhull_globals(coordT* points, int numpoints, int dim, boolT ismalloc)
	{
		int seed = 0, pointsneeded, extra = 0, i, randi, k;
		boolT printgeom = False, printmath = False, printcoplanar = False;
		realT randr;
		realT factorial;

		qh.POINTSmalloc = ismalloc;
		qh.first_point = points;
		qh.num_points = numpoints;
		qh.hull_dim = qh.input_dim = dim;
		if (qh.NOpremerge == 0 && qh.MERGEexact == 0 && qh.PREmerge == 0 && qh.JOGGLEmax > REALmax / 2)
		{
			qh.MERGING = True;
			if (qh.hull_dim <= 4)
			{
				qh.PREmerge = True;
				qh_option("_pre-merge", null, null);
			}
			else
			{
				qh.MERGEexact = True;
				qh_option("_merge-exact", null, null);
			}
		}
		if (qh.NOpremerge == 0 && qh.JOGGLEmax > REALmax / 2)
		{
		}
		if (qh.JOGGLEmax < REALmax / 2 && qh.DELAUNAY != 0 && qh.SCALEinput == 0 && qh.SCALElast == 0)
		{
			qh.SCALElast = True;
			qh_option("Qbbound-last-qj", null, null);
		}
		if (qh.MERGING != 0 && qh.POSTmerge == 0 && qh.premerge_cos > REALmax / 2
		&& qh.premerge_centrum == 0)
		{
			qh.ZEROcentrum = True;
			qh.ZEROall_ok = True;
			qh_option("_zero-centrum", null, null);
		}
		if ((qh.KEEParea != 0 || qh.KEEPminArea < REALmax / 2 || qh.KEEPmerge != 0 || qh.DELAUNAY != 0)
		 && !(qh.PRINTgood != 0 || qh.PRINTneighbors != 0))
		{
			qh.PRINTgood = True;
			qh_option("Pgood", null, null);
		}
		if (qh.DELAUNAY != 0 && qh.KEEPcoplanar != 0 && qh.KEEPinside == 0)
		{
			qh.KEEPinside = True;
			qh_option("Qinterior-keep", null, null);
		}
		if (qh.DELAUNAY != 0 && qh.HALFspace != 0)
		{
			ivp_message("qhull input error: can not use Delaunay ('d') or Voronoi ('v') with halfspace intersection ('H')\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.DELAUNAY == 0 && (qh.UPPERdelaunay != 0 || qh.ATinfinity != 0))
		{
			ivp_message("qhull input error: use upper-Delaunay ('Qu') or infinity-point ('Qz') with Delaunay ('d') or Voronoi ('v')\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.UPPERdelaunay != 0 && qh.ATinfinity != 0)
		{
			ivp_message("qhull input error: can not use infinity-point ('Qz') with upper-Delaunay ('Qu')\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.SCALElast != 0 && qh.DELAUNAY == 0)
			ivp_message("qhull input warning: option 'Qbb' (scale-last-coordinate) is normally used with 'd' or 'v'\n");
		qh.DOcheckmax = qh_boolT(qh.FORCEoutput == 0 && qh.SKIPcheckmax == 0 && qh.MERGING != 0);
		qh.KEEPnearinside = qh_boolT(qh.DOcheckmax != 0 && !(qh.KEEPinside != 0 && qh.KEEPcoplanar != 0)
					&& qh.NOnearinside == 0);
		if (qh.MERGING != 0)
			qh.CENTERtype = qh_AScentrum;
		else if (qh.VORONOI != 0)
			qh.CENTERtype = qh_ASvoronoi;
		if (qh.TESTvneighbors != 0 && qh.MERGING == 0)
		{
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.PROJECTinput != 0 || (qh.DELAUNAY != 0 && qh.PROJECTdelaunay != 0))
		{
			qh.hull_dim -= qh.PROJECTinput;
			if (qh.DELAUNAY != 0)
			{
				qh.hull_dim++;
				extra = 1;
			}
		}
		if (qh.hull_dim <= 1)
		{
			qh_errexit(qh_ERRinput, null, null);
		}
		for (k = 2, factorial = 1.0; k < qh.hull_dim; k++)
			factorial *= k;
		qh.AREAfactor = 1.0 / factorial;
		qh.normal_size = qh.hull_dim * sizeof(coordT);
		qh.center_size = qh.normal_size - sizeof(coordT);
		pointsneeded = qh.hull_dim + 1;
		if (qh.hull_dim > qh_DIMmergeVertex)
		{
			qh.MERGEvertices = False;
			qh_option("Q3-no-merge-vertices-dim-high", null, null);
		}
		if (qh.GOODpoint != 0)
			pointsneeded++;
		if (qh.RERUN > 1)
		{
			qh.TRACElastrun = qh.IStracing;
			if (qh.IStracing != -1)
				qh.IStracing = 0;
		}
		else if (qh.TRACEpoint != -1 || qh.TRACEdist < REALmax / 2 || qh.TRACEmerge != 0)
		{
			qh.TRACElevel = (qh.IStracing != 0 ? qh.IStracing : 3);
			qh.IStracing = 0;
		}
		if (qh.ROTATErandom == 0 || qh.ROTATErandom == -1)
		{
			seed = unchecked((int)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
			if (qh.ROTATErandom == -1)
			{
				seed = -seed;
				qh_option("QRandom-seed", seed, null);
			}
			else
				qh_option("QRotate-random", seed, null);
			qh.ROTATErandom = seed;
		}
		seed = qh.ROTATErandom;
		if (seed == int.MinValue)
			seed = 1;
		else if (seed < 0)
			seed = -seed;
		qh_RANDOMseed_(seed);
		randr = 0.0;
		for (i = 1000; i-- != 0;)
		{
			randi = qh_RANDOMint;
			randr += randi;
			if (randi > qh_RANDOMmax)
			{
				ivp_message("qhull configuration error (qh_RANDOMmax in user.h):\n" +
					$"   random integer {randi} > qh_RANDOMmax ({qh_printf_g(qh_RANDOMmax, 0, 8)})\n");
				qh_errexit(qh_ERRinput, null, null);
			}
		}
		qh_RANDOMseed_(seed);
		randr = randr / 1000;
		if (randr < qh_RANDOMmax / 10
		|| randr > qh_RANDOMmax * 5)
			ivp_message("qhull configuration warning (qh_RANDOMmax in user.h):\n" +
				$"   average of 1000 random integers ({qh_printf_g(randr, 0, 2)}) is much different than expected ({qh_printf_g(qh_RANDOMmax / 2, 0, 2)}).\n" +
				$"   Is qh_RANDOMmax ({qh_RANDOMmax.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}) wrong?\n");
		qh.RANDOMa = 2.0 * qh.RANDOMfactor / qh_RANDOMmax;
		qh.RANDOMb = 1.0 - qh.RANDOMfactor;
#pragma warning disable CS0162
		if (qh_HASHfactor < 1.1)
		{
			qh_errexit(qh_ERRqhull, null, null);
		}
#pragma warning restore CS0162
		if (numpoints + extra < pointsneeded)
		{
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.PRINTtransparent != 0)
		{
			if (qh.hull_dim != 4 || qh.DELAUNAY == 0 || qh.VORONOI != 0 || qh.DROPdim >= 0)
			{
				qh_errexit(qh_ERRinput, null, null);
			}
			qh.DROPdim = 3;
			qh.PRINTridges = True;
		}
		for (i = (int)qh_PRINTEND; i-- != 0;)
		{
			if (qh.PRINTout[i] == qh_PRINTgeom)
				printgeom = True;
			else if (qh.PRINTout[i] == qh_PRINTmathematica)
				printmath = True;
			else if (qh.PRINTout[i] == qh_PRINTcoplanars)
				printcoplanar = True;
			else if (qh.PRINTout[i] == qh_PRINTpointnearest)
				printcoplanar = True;
			else if (qh.PRINTout[i] == qh_PRINTpointintersect && qh.HALFspace == 0)
			{
				ivp_message("qhull input error: option 'Fp' is only used for \nhalfspace intersection ('Hn,n,n').\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			else if (qh.PRINTout[i] == qh_PRINTtriangles
			&& (qh.HALFspace != 0 || qh.VORONOI != 0))
			{
				ivp_message("qhull input error: option 'Ft' is not available for Voronoi vertices or halfspace intersection\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			else if (qh.PRINTout[i] == qh_PRINTcentrums && qh.VORONOI != 0)
			{
				ivp_message("qhull input error: option 'Fc' is not available for Voronoi vertices ('v')\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			else if (qh.PRINTout[i] == qh_PRINTvertices)
			{
				if (qh.VORONOI != 0)
					qh_option("Fvoronoi", null, null);
				else
					qh_option("Fvertices", null, null);
			}
		}
		if (qh.KEEPcoplanar == 0 && qh.KEEPinside == 0 && qh.ONLYgood == 0)
		{
			if ((qh.PRINTcoplanar != 0 && qh.PRINTspheres != 0) || printcoplanar != 0)
				ivp_message("qhull input warning: options 'Fc', 'FP', and 'Gp' need option 'Qc' or 'Qi' to record coplanar/inside points\n");
		}
		if (printmath != 0 && (qh.hull_dim > 3 || qh.VORONOI != 0 || qh.HALFspace != 0))
		{
			ivp_message("qhull input error: Mathematica output is only available for 2-d and 3-d convex hulls and Delaunay triangulations\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (printgeom != 0)
		{
			if (qh.hull_dim > 4)
			{
				ivp_message("qhull input error: Geomview output is only available for 2-d, 3-d and 4-d\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			if (qh.PRINTnoplanes != 0 && (qh.PRINTcoplanar + qh.PRINTcentrums
			 + qh.PRINTdots + qh.PRINTspheres + qh.DOintersections + qh.PRINTridges) == 0)
			{
				ivp_message("qhull input error: no output specified for Geomview\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			if (qh.VORONOI != 0 && (qh.hull_dim > 3 || qh.DROPdim >= 0))
			{
				ivp_message("qhull input error: Geomview output for Voronoi diagrams only for 2-d\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			if (qh.hull_dim == 4 && qh.DROPdim == -1 &&
				(qh.PRINTcoplanar != 0 || qh.PRINTspheres != 0 || qh.PRINTcentrums != 0))
			{
				ivp_message("qhull input warning: coplanars, vertices, and centrums output not\n" +
					"available for 4-d output (ignored).  Could use 'GDn' instead.\n");
				qh.PRINTcoplanar = qh.PRINTspheres = qh.PRINTcentrums = False;
			}
		}
		qh.PRINTdim = qh.hull_dim;
		if (qh.DROPdim >= 0)
		{
			if (qh.DROPdim < qh.hull_dim)
			{
				qh.PRINTdim--;
				if (printgeom == 0 || qh.hull_dim < 3)
					ivp_message($"qhull input warning: drop dimension 'GD{qh.DROPdim}' is only available for 3-d/4-d Geomview\n");
			}
			else
				qh.DROPdim = -1;
		}
		else if (qh.VORONOI != 0)
		{
			qh.DROPdim = qh.hull_dim - 1;
			qh.PRINTdim = qh.hull_dim - 1;
		}
	}

	public static void qh_initqhull_mem()
	{
		int numsizes;
		int i;

		numsizes = 8 + 10;
		qh_meminitbuffers(qh.IStracing, qh_MEMalign, numsizes,
				qh_MEMbufsize, qh_MEMinitbuf);
		qh_memsize(sizeof_vertexT);
		if (qh.MERGING != 0)
		{
			qh_memsize(sizeof_ridgeT);
			qh_memsize(sizeof_mergeT);
		}
		qh_memsize(sizeof_facetT);
		qh_memsize(sizeof_hashentryT);
		i = sizeof_setT + (qh.hull_dim - 1) * SETelemsize;
		qh_memsize(i);
		qh_memsize(qh.normal_size);
		i += SETelemsize;
		qh_memsize(i);
		qh_user_memsizes();
		qh_memsetup();
	}

	public static void qh_initqhull_start(FILE? infile, FILE? outfile, FILE? errfile)
	{
		qh_qh = new qhT();
		qh.qhull += "qhull";
		qh_initstatistics();
		qh.ANGLEmerge = True;
		qh.DROPdim = -1;
		qh.ferr = errfile;
		qh.fin = infile;
		qh.fout = outfile;
		qh.furthest_id = -1;
		qh.JOGGLEmax = REALmax;
		qh.KEEPminArea = REALmax;
		qh.last_low = REALmax;
		qh.last_high = REALmax;
		qh.last_newhigh = REALmax;
		qh.max_outside = 0.0;
		qh.max_vertex = 0.0;
		qh.MAXabs_coord = 0.0;
		qh.MAXsumcoord = 0.0;
		qh.MAXwidth = -REALmax;
		qh.MERGEindependent = True;
		qh.MINdenom_1 = 0.0;
		qh.MINoutside = 0.0;
		qh.MINvisible = REALmax;
		qh.MAXcoplanar = REALmax;
		qh.outside_err = REALmax;
		qh.premerge_centrum = 0.0;
		qh.premerge_cos = REALmax;
		qh.PRINTprecision = True;
		qh.PRINTradius = 0.0;
		qh.postmerge_cos = REALmax;
		qh.postmerge_centrum = 0.0;
		qh.ROTATErandom = int.MinValue;
		qh.MERGEvertices = True;
		qh.totarea = 0.0;
		qh.totvol = 0.0;
		qh.TRACEdist = REALmax;
		qh.TRACEpoint = -1;
		qh.tracefacet_id = uint.MaxValue;
		qh.tracevertex_id = uint.MaxValue;
		qh_RANDOMseed_(1);
	}

	public static void qh_initthresholds(byte* command)
	{
		realT value;
		int index, maxdim, k;
		byte* s = command;
		byte key;

		maxdim = qh.input_dim;
		if (qh.DELAUNAY != 0 && (qh.PROJECTdelaunay != 0 || qh.PROJECTinput != 0))
			maxdim++;
		while (*s != 0)
		{
			if (*s == '-')
				s++;
			if (*s == 'P')
			{
				s++;
				while (*s != 0 && !isspace(key = *s++))
				{
					if (key == 'd' || key == 'D')
					{
						if (!isdigit(*s))
						{
							continue;
						}
						index = qh_strtol(s, &s);
						if (index >= qh.hull_dim)
						{
							continue;
						}
						if (*s == ':')
						{
							s++;
							value = qh_strtod(s, &s);
							if (fabs((double)value) > 1.0)
							{
								continue;
							}
						}
						else
							value = 0.0;
						if (key == 'd')
							qh.lower_threshold[index] = value;
						else
							qh.upper_threshold[index] = value;
					}
				}
			}
			else if (*s == 'Q')
			{
				s++;
				while (*s != 0 && !isspace(key = *s++))
				{
					if (key == 'b' && *s == 'B')
					{
						s++;
						for (k = maxdim; k-- != 0;)
						{
							qh.lower_bound[k] = -qh_DEFAULTbox;
							qh.upper_bound[k] = qh_DEFAULTbox;
						}
					}
					else if (key == 'b' && *s == 'b')
						s++;
					else if (key == 'b' || key == 'B')
					{
						if (!isdigit(*s))
						{
							continue;
						}
						index = qh_strtol(s, &s);
						if (index >= maxdim)
						{
							continue;
						}
						if (*s == ':')
						{
							s++;
							value = qh_strtod(s, &s);
						}
						else if (key == 'b')
							value = -qh_DEFAULTbox;
						else
							value = qh_DEFAULTbox;
						if (key == 'b')
							qh.lower_bound[index] = value;
						else
							qh.upper_bound[index] = value;
					}
				}
			}
			else
			{
				while (*s != 0 && !isspace(*s))
					s++;
			}
			while (isspace(*s))
				s++;
		}
		for (k = qh.hull_dim; k-- != 0;)
		{
			if (qh.lower_threshold[k] > -REALmax / 2)
			{
				qh.GOODthreshold = True;
				if (qh.upper_threshold[k] < REALmax / 2)
				{
					qh.SPLITthresholds = True;
					qh.GOODthreshold = False;
					break;
				}
			}
			else if (qh.upper_threshold[k] < REALmax / 2)
				qh.GOODthreshold = True;
		}
	}
}
