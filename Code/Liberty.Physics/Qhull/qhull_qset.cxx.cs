namespace Liberty.Physics;

public static unsafe partial class qhull_qset
{

	public static void qh_setaddnth(ref setT? setp, int nth, object? newelem)
	{
		int oldsize, i;
		int oldp, newp;

		if (setp == null || setp.e[setp.maxsize].i == 0)
		{
			qh_setlarger(ref setp);
		}
		setT set = setp!;
		oldsize = set.e[set.maxsize].i - 1;
		if (nth < 0 || nth > oldsize)
		{
			ivp_message($"qhull internal error (qh_setaddnth): nth {nth} is out-of-bounds for set:\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		set.e[set.maxsize].i++;
		oldp = oldsize;
		newp = oldp + 1;
		for (i = oldsize - nth + 1; i-- != 0;)
			set.e[newp--].p = set.e[oldp--].p;
		set.e[newp].p = newelem;
	}

	public static void qh_setappend(ref setT? setp, object? newelem)
	{
		int endp;

		if (newelem == null)
			return;
		if (setp == null || setp.e[setp.maxsize].i == 0)
		{
			qh_setlarger(ref setp);
		}
		setT set = setp!;
		set.e[endp = (set.e[set.maxsize].i++ - 1)].p = newelem;
		set.e[++endp].p = null;
	}

	public static void qh_setappend_set(ref setT? setp, setT? setA)
	{
		int sizeA, size;
		setT? oldset;

		if (setA == null)
			return;
		sizeA = SETreturnsize_(setA);
		if (setp == null)
			setp = qh_setnew(sizeA);
		if ((size = setp.e[setp.maxsize].i) == 0)
			size = setp.maxsize;
		else
			size--;
		if (size + sizeA > setp.maxsize)
		{
			oldset = setp;
			setp = qh_setcopy(oldset, sizeA);
			qh_setfree(ref oldset);
		}
		setp.e[setp.maxsize].i = size + sizeA + 1;
		if (sizeA > 0)
			System.Array.Copy(setA.e, 0, setp.e, size, sizeA + 1);
	}

	public static void qh_setappend2ndlast(ref setT? setp, object? newelem)
	{
		int endp, lastp;

		if (setp == null || setp.e[setp.maxsize].i == 0)
		{
			qh_setlarger(ref setp);
		}
		setT set = setp!;
		endp = set.e[set.maxsize].i++ - 1;
		lastp = endp - 1;
		set.e[endp++].p = set.e[lastp].p;
		set.e[endp].p = null;
		set.e[lastp].p = newelem;
	}

	public static void qh_setcheck(setT? set, string tname, int id)
	{
		int maxsize, size;
		int waserr = 0;

		if (set == null)
			return;
		size = SETreturnsize_(set);
		maxsize = set.maxsize;
		if (size > maxsize || maxsize == 0)
		{
			ivp_message($"qhull internal error (qh_setcheck): actual size {size} of {tname}{id} is greater than max size {maxsize}\n");
			waserr = 1;
		}
		else if (set.e[size].p != null)
		{
			ivp_message($"qhull internal error (qh_setcheck): {tname}{id} (size {maxsize} max {size - 1}) is not null terminated.\n");
			waserr = 1;
		}
		if (waserr != 0)
		{
			qh_errexit(qhmem_ERRqhull, null, null);
		}
	}

	public static void qh_setcompact(setT? set)
	{
		int size;
		int destp, elemp, endp, firstp;

		if (set == null)
			return;
		size = SETreturnsize_(set);
		destp = elemp = firstp = 0;
		endp = destp + size;
		while (true)
		{
			if ((set.e[destp++].p = set.e[elemp++].p) == null)
			{
				destp--;
				if (elemp > endp)
					break;
			}
		}
		qh_settruncate(set, destp - firstp);
	}

	public static setT qh_setcopy(setT set, int extra)
	{
		setT newset;
		int size;

		if (extra < 0)
			extra = 0;
		size = SETreturnsize_(set);
		newset = qh_setnew(size + extra);
		newset.e[newset.maxsize].i = size + 1;
		System.Array.Copy(set.e, 0, newset.e, 0, size + 1);
		return (newset);
	}

	public static object? qh_setdel(setT? set, object? oldelem)
	{
		int elemp, lastp;

		if (set == null)
			return null;
		elemp = 0;
		while (!qh_sameelem(set.e[elemp].p, oldelem) && set.e[elemp].p != null)
			elemp++;
		if (set.e[elemp].p != null)
		{
			if ((set.e[set.maxsize].i--) == 0)
				set.e[set.maxsize].i = set.maxsize;
			lastp = set.e[set.maxsize].i - 1;
			set.e[elemp].p = set.e[lastp].p;
			set.e[lastp].p = null;
			return oldelem;
		}
		return null;
	}

	public static object? qh_setdellast(setT? set)
	{
		int setsize;
		int maxsize;
		object? returnvalue;

		if (set == null || (set.e[0].p) == null)
			return null;
		if ((setsize = set.e[set.maxsize].i) != 0)
		{
			returnvalue = set.e[setsize - 2].p;
			set.e[setsize - 2].p = null;
			set.e[set.maxsize].i--;
		}
		else
		{
			maxsize = set.maxsize;
			returnvalue = set.e[maxsize - 1].p;
			set.e[maxsize - 1].p = null;
			set.e[set.maxsize].i = maxsize;
		}
		return returnvalue;
	}

	public static object? qh_setdelnth(setT set, int nth)
	{
		int elemp, lastp;
		object? elem;

		elemp = nth;
		if ((set.e[set.maxsize].i--) == 0)
			set.e[set.maxsize].i = set.maxsize;
		if (nth < 0 || nth >= set.e[set.maxsize].i)
		{
			ivp_message($"qhull internal error (qh_setaddnth): nth {nth} is out-of-bounds for set:\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		lastp = set.e[set.maxsize].i - 1;
		elem = set.e[elemp].p;
		set.e[elemp].p = set.e[lastp].p;
		set.e[lastp].p = null;
		return elem;
	}

	public static object? qh_setdelnthsorted(setT set, int nth)
	{
		int newp, oldp;
		object? elem;

		if (nth < 0 || (set.e[set.maxsize].i != 0 && nth >= set.e[set.maxsize].i - 1) || nth >= set.maxsize)
		{
			ivp_message($"qhull internal error (qh_setaddnth): nth {nth} is out-of-bounds for set:\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		newp = nth;
		elem = set.e[newp].p;
		oldp = newp + 1;
		while ((set.e[newp++].p = set.e[oldp++].p) != null)
			;
		if ((set.e[set.maxsize].i--) == 0)
			set.e[set.maxsize].i = set.maxsize;
		return elem;
	}

	public static object? qh_setdelsorted(setT? set, object? oldelem)
	{
		int newp, oldp;

		if (set == null)
			return null;
		newp = 0;
		while (!qh_sameelem(set.e[newp].p, oldelem) && set.e[newp].p != null)
			newp++;
		if (set.e[newp].p != null)
		{
			oldp = newp + 1;
			while ((set.e[newp++].p = set.e[oldp++].p) != null)
				;
			if ((set.e[set.maxsize].i--) == 0)
				set.e[set.maxsize].i = set.maxsize;
			return oldelem;
		}
		return null;
	}

	public static int qh_setequal(setT setA, setT setB)
	{
		int sizeA, sizeB;

		sizeA = SETreturnsize_(setA);
		sizeB = SETreturnsize_(setB);
		if (sizeA != sizeB)
			return 0;
		if (sizeA == 0)
			return 1;
		for (int k = 0; k < sizeA; k++)
		{
			if (!qh_sameelem(setA.e[k].p, setB.e[k].p))
				return 0;
		}
		return 1;
	}

	public static int qh_setequal_except(setT setA, object? skipelemA, setT setB, object? skipelemB)
	{
		int elemA, elemB;
		int skip = 0;

		elemA = 0;
		elemB = 0;
		while (true)
		{
			if (qh_sameelem(setA.e[elemA].p, skipelemA))
			{
				skip++;
				elemA++;
			}
			if (skipelemB != null)
			{
				if (qh_sameelem(setB.e[elemB].p, skipelemB))
				{
					skip++;
					elemB++;
				}
			}
			else if (!qh_sameelem(setA.e[elemA].p, setB.e[elemB].p))
			{
				skip++;
				if ((skipelemB = setB.e[elemB++].p) == null)
					return 0;
			}
			if (setA.e[elemA].p == null)
				break;
			if (!qh_sameelem(setA.e[elemA++].p, setB.e[elemB++].p))
				return 0;
		}
		if (skip != 2 || setB.e[elemB].p != null)
			return 0;
		return 1;
	}

	public static int qh_setequal_skip(setT setA, int skipA, setT setB, int skipB)
	{
		int elemA, elemB, skipAp, skipBp;

		elemA = 0;
		elemB = 0;
		skipAp = skipA;
		skipBp = skipB;
		while (true)
		{
			if (elemA == skipAp)
				elemA++;
			if (elemB == skipBp)
				elemB++;
			if (setA.e[elemA].p == null)
				break;
			if (!qh_sameelem(setA.e[elemA++].p, setB.e[elemB++].p))
				return 0;
		}
		if (setB.e[elemB].p != null)
			return 0;
		return 1;
	}

	public static void qh_setfree(ref setT? setp)
	{
		if (setp != null)
		{
			setp = null;
		}
	}

	public static void qh_setfreelong(ref setT? setp)
	{
		int size;

		if (setp != null)
		{
			size = sizeof_setT + ((setp.maxsize) * SETelemsize);
			if (size > qhmem.LASTsize)
			{
				setp = null;
			}
		}
	}

	public static int qh_setin(setT? set, object? setelem)
	{
		object? elem;
		int elemp;

		elem = null; if (set != null) for (elemp = 0; (elem = set.e[elemp++].p) != null;)
		{
			if (qh_sameelem(elem, setelem))
				return 1;
		}
		return 0;
	}

	public static int qh_setindex(setT? set, object? atelem)
	{
		int elem;
		int size, i;

		if (set == null)
			return -1;
		size = SETreturnsize_(set);
		if (size > set.maxsize)
			return -1;
		elem = 0;
		for (i = 0; i < size; i++)
		{
			if (qh_sameelem(set.e[elem++].p, atelem))
				return i;
		}
		return -1;
	}

	public static void qh_setlarger(ref setT? oldsetp)
	{
		int size = 1;
		setT newset;
		setT? set, oldset;
		int setp;

		if (oldsetp != null)
		{
			oldset = oldsetp;
			size = SETreturnsize_(oldset);
			qhmem.cntlarger++;
			qhmem.totlarger += size + 1;
			newset = qh_setnew(2 * size);
			System.Array.Copy(oldset.e, 0, newset.e, 0, size + 1);
			newset.e[newset.maxsize].i = size + 1;
			set = null; if (qhmem.tempstack != null) for (setp = 0; (set = (setT?)qhmem.tempstack.e[setp++].p) != null;)
			{
				if (set == oldset)
					qhmem.tempstack.e[setp - 1].p = newset;
			}
			qh_setfree(ref oldsetp);
		}
		else
			newset = qh_setnew(3);
		oldsetp = newset;
	}

	public static object? qh_setlast(setT? set)
	{
		int size;

		if (set != null)
		{
			size = set.e[set.maxsize].i;
			if (size == 0)
				return SETelem_(set, set.maxsize - 1);
			else if (size > 1)
				return SETelem_(set, size - 2);
		}
		return null;
	}

	public static setT qh_setnew(int setsize)
	{
		setT set;
		int sizereceived;
		int size;

		if (setsize == 0)
			setsize++;
		size = sizeof_setT + setsize * SETelemsize;
		if ((uint)size <= (uint)qhmem.LASTsize)
		{
			sizereceived = qhmem.sizetable[qhmem.indextable[size]];
			if (sizereceived > size)
				setsize += (sizereceived - size) / SETelemsize;
		}
		set = new setT(setsize);
		set.maxsize = setsize;
		set.e[setsize].i = 1;
		set.e[0].p = null;
		return (set);
	}

	public static setT qh_setnew_delnthsorted(setT set, int size, int nth, int prepend)
	{
		setT newset;
		int oldp, newp;
		int tailsize = size - nth - 1, newsize;

		if (tailsize < 0)
		{
			ivp_message($"qhull internal error (qh_setaddnth): nth {nth} is out-of-bounds for set:\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		newsize = size - 1 + prepend;
		newset = qh_setnew(newsize);
		newset.e[newset.maxsize].i = newsize + 1;
		oldp = 0;
		newp = 0 + prepend;
		switch (nth)
		{
			case 0:
				break;
			case 1:
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			case 2:
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			case 3:
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			case 4:
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			default:
				System.Array.Copy(set.e, oldp, newset.e, newp, nth);
				newp += nth;
				oldp += nth;
				break;
		}
		oldp++;
		switch (tailsize)
		{
			case 0:
				break;
			case 1:
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			case 2:
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			case 3:
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			case 4:
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				newset.e[newp++].p = set.e[oldp++].p;
				break;
			default:
				System.Array.Copy(set.e, oldp, newset.e, newp, tailsize);
				newp += tailsize;
				break;
		}
		newset.e[newp].p = null;
		return (newset);
	}

	public static void qh_setreplace(setT set, object? oldelem, object? newelem)
	{
		int elemp;

		elemp = 0;
		while (!qh_sameelem(set.e[elemp].p, oldelem) && set.e[elemp].p != null)
			elemp++;
		if (set.e[elemp].p != null)
			set.e[elemp].p = newelem;
		else
		{
			ivp_message($"qhull internal error (qh_setreplace): elem {oldelem} not found in set\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
	}

	public static int qh_setsize(setT? set)
	{
		int size;

		if (set == null)
			return (0);
		if ((size = set.e[set.maxsize].i) != 0)
		{
			size--;
			if (size > set.maxsize)
			{
				ivp_message($"qhull internal error (qh_setsize): current set size {size} is greater than maximum size {set.maxsize}\n");
				qh_errexit(qhmem_ERRqhull, null, null);
			}
		}
		else
			size = set.maxsize;
		return size;
	}

	public static setT qh_settemp(int setsize)
	{
		setT newset;

		newset = qh_setnew(setsize);
		qh_setappend(ref qhmem.tempstack, newset);
		if (qhmem.IStracing >= 5)
			ivp_message($"qh_settemp: temp set {newset} of {newset.maxsize} elements, depth {qh_setsize(qhmem.tempstack)}\n");
		return newset;
	}

	public static void qh_settempfree(ref setT? set)
	{
		setT stackedset;

		if (set == null)
			return;
		stackedset = qh_settemppop();
		if (stackedset != set)
		{
			qh_settemppush(stackedset);
			ivp_message($"qhull internal error (qh_settempfree): set {set} (size {qh_setsize(set)}) was not last temporary allocated (depth {qh_setsize(qhmem.tempstack) + 1}, set {stackedset}, size {qh_setsize(stackedset)})\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		qh_setfree(ref set);
	}

	public static void qh_settempfree_all()
	{
		setT? set;
		int setp;

		set = null; if (qhmem.tempstack != null) for (setp = 0; (set = (setT?)qhmem.tempstack.e[setp++].p) != null;)
			qh_setfree(ref set);
		qh_setfree(ref qhmem.tempstack);
	}

	public static setT qh_settemppop()
	{
		setT? stackedset;

		stackedset = (setT?)qh_setdellast(qhmem.tempstack);
		if (stackedset == null)
		{
			ivp_message("qhull internal error (qh_settemppop): pop from empty temporary stack\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		if (qhmem.IStracing >= 5)
			ivp_message($"qh_settemppop: depth {qh_setsize(qhmem.tempstack) + 1} temp set {stackedset} of {qh_setsize(stackedset)} elements\n");
		return stackedset!;
	}

	public static void qh_settemppush(setT? set)
	{
		qh_setappend(ref qhmem.tempstack, set);
		if (qhmem.IStracing >= 5)
			ivp_message($"qh_settemppush: depth {qh_setsize(qhmem.tempstack)} temp set {set} of {qh_setsize(set)} elements\n");
	}

	public static void qh_settruncate(setT set, int size)
	{
		if (size < 0 || size > set.maxsize)
		{
			ivp_message($"qhull internal error (qh_settruncate): size {size} out of bounds for set:\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		set.e[set.maxsize].i = size + 1;
		set.e[size].p = null;
	}

	public static int qh_setunique(ref setT? set, object? elem)
	{
		if (qh_setin(set, elem) == 0)
		{
			qh_setappend(ref set, elem);
			return 1;
		}
		return 0;
	}

	public static void qh_setzero(setT set, int index, int size)
	{
		int count;

		if (index < 0 || index >= size || size > set.maxsize)
		{
			ivp_message($"qhull internal error (qh_setzero): index {index} or size {size} out of bounds for set:\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		set.e[set.maxsize].i = size + 1;
		count = size - index + 1;
		System.Array.Clear(set.e, index, count);
	}
}
