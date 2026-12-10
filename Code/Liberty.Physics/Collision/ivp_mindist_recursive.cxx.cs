
namespace Liberty.Physics;

public unsafe partial class IVP_Mindist_Recursive
{
	protected internal override void mindist_rescue_push()
	{
	}

	public override void do_impact()
	{
		IVP_Environment env = get_environment();

		IVP_Synapse_Real syn0 = this.get_synapse(0);
		IVP_Synapse_Real syn1 = this.get_synapse(1);

		if (this.get_spawned_mindist_count() > ivp_mindist_settings.max_spawned_mindist_count)
			goto do_impact;

		switch (syn0.get_status())
		{
			case IVP_ST_BALL:
			case IVP_ST_POINT:
				switch (syn1.get_status())
				{
					case IVP_ST_BALL:
					case IVP_ST_POINT:
						goto do_impact;
					case IVP_ST_EDGE:
						if (syn1.get_edge()->get_is_virtual() == 0) goto do_impact;
						recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
						break;
					case IVP_ST_TRIANGLE:
						if (syn1.get_edge()->get_triangle()->get_is_virtual() == 0) goto do_impact;
						recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
						break;
					default: throw ivp_fatal_error();
				}
				break;

			case IVP_ST_EDGE:
				switch (syn1.get_status())
				{
					case IVP_ST_BALL:
					case IVP_ST_POINT:
						if (syn0.get_edge()->get_triangle()->get_is_virtual() == 0) goto do_impact;
						recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
						break;
					case IVP_ST_EDGE:
						if (syn1.get_edge()->get_is_virtual() == 0)
						{
							if (syn0.get_edge()->get_is_virtual() == 0)
							{
								goto do_impact;
							}
							recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
							break;
						}
						if (syn0.get_edge()->get_is_virtual() == 0)
						{
							recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
							break;
						}
						{
							IVP_Compact_Ledge* l0 = syn0.get_edge()->get_triangle()->get_compact_ledge();
							IVP_Compact_Ledge* l1 = syn1.get_edge()->get_triangle()->get_compact_ledge();

							IVP_Compact_Ledgetree_Node* n0 = l0->get_ledgetree_node();
							IVP_Compact_Ledgetree_Node* n1 = l1->get_ledgetree_node();
							if (n0->radius > n1->radius)
							{
								recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
							}
							else
							{
								recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
							}
						}
						break;
					default: throw ivp_fatal_error();
				}
				break;
			case IVP_ST_TRIANGLE:
				if (syn0.get_edge()->get_triangle()->get_is_virtual() == 0) goto do_impact;
				recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
				break;
			default:
				throw ivp_fatal_error();
		}
		{
			IVP_Mindist_Manager mm = env.get_mindist_manager();
			mm.remove_exact_mindist(this);

			IVP_DOUBLE dist0 = 0, dist1 = 0;
			env.get_range_manager().get_coll_range_intra_objects(syn0.get_object(), syn1.get_object(), ref dist0, ref dist1);
			IVP_Mindist_Manager.insert_lazy_hull_mindist(this, dist0 + dist1);
			this.mindist_status = IVP_MD_HULL_RECURSIVE;
			this.recheck_recursive_childs(dist0 + dist1);
			return;
		}
	do_impact:
		{
			base.do_impact();
			return;
		}
	}

	public void exact_phantom_mindist_went_invalid(IVP_Mindist_Manager mm)
	{
		IVP_Synapse_Real syn0 = this.get_synapse(0);
		IVP_Synapse_Real syn1 = this.get_synapse(1);

		if (this.get_spawned_mindist_count() > ivp_mindist_settings.max_spawned_mindist_count)
		{
			return;
		}

		IVP_Compact_Ledge* l0 = syn0.get_edge()->get_compact_ledge();
		IVP_Compact_Ledge* l1 = syn1.get_edge()->get_compact_ledge();

		if (l0->is_terminal() != IVP_FALSE)
		{
			recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
		}
		else if (l1->is_terminal() != IVP_FALSE)
		{
			recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
		}
		else
		{
			IVP_Compact_Ledgetree_Node* n0 = l0->get_ledgetree_node();
			IVP_Compact_Ledgetree_Node* n1 = l1->get_ledgetree_node();
			if (n0->radius > n1->radius)
			{
				recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
			}
			else
			{
				recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
			}
		}

		IVP_DOUBLE dist0 = 0, dist1 = 0;
		IVP_Environment env = syn0.get_object().get_environment();
		env.get_range_manager().get_coll_range_intra_objects(syn0.get_object(), syn1.get_object(), ref dist0, ref dist1);

		this.mindist_status = IVP_MD_HULL_RECURSIVE;

		this.recheck_recursive_childs(dist0 + dist1);
	}

	public override void exact_mindist_went_invalid(IVP_Mindist_Manager mm)
	{
		IVP_Synapse_Real syn0 = this.get_synapse(0);
		IVP_Synapse_Real syn1 = this.get_synapse(1);

		if (this.get_spawned_mindist_count() > ivp_mindist_settings.max_spawned_mindist_count)
		{
			mm.remove_exact_mindist(this);
			mm.insert_invalid_mindist(this);
			return;
		}

		IVP_Compact_Ledge* l0 = syn0.get_edge()->get_compact_ledge();
		IVP_Compact_Ledge* l1 = syn1.get_edge()->get_compact_ledge();

		if (l0->is_terminal() != IVP_FALSE)
		{
			recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
		}
		else if (l1->is_terminal() != IVP_FALSE)
		{
			recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
		}
		else
		{
			IVP_Compact_Ledgetree_Node* n0 = l0->get_ledgetree_node();
			IVP_Compact_Ledgetree_Node* n1 = l1->get_ledgetree_node();
			if (n0->radius > n1->radius)
			{
				recursive_status = IVP_MR_FIRST_SYNAPSE_RECURSIVE;
			}
			else
			{
				recursive_status = IVP_MR_SECOND_SYNAPSE_RECURSIVE;
			}
		}
		mm.remove_exact_mindist(this);

		IVP_DOUBLE dist0 = 0, dist1 = 0;
		IVP_Environment env = syn0.get_object().get_environment();
		env.get_range_manager().get_coll_range_intra_objects(syn0.get_object(), syn1.get_object(), ref dist0, ref dist1);
		IVP_Mindist_Manager.insert_lazy_hull_mindist(this, dist0 + dist1);

		this.mindist_status = IVP_MD_HULL_RECURSIVE;

		this.recheck_recursive_childs(dist0 + dist1);
	}

	private void delete_all_children()
	{
		int l = mindists.len();
		for (int i = mindists.len() - 1; i >= 0; i--)
		{
			IVP_Collision ma = mindists.element_at(i);
			ma.Delete();
		}
		this.change_spawned_mindist_count(-l);
		mindists.clear();
	}

	public IVP_Mindist_Recursive(IVP_Environment env, IVP_Collision_Delegator del) : base(env, del)
	{
		recursive_status = IVP_MR_NORMAL;
	}

	protected override void Destruct()
	{
		delete_all_children();
		base.Destruct();
	}

	public void collision_is_going_to_be_deleted_event(IVP_Collision c)
	{
		mindists.remove_allow_resort(c);
	}

	private void recheck_recursive_childs(IVP_DOUBLE dist_intra)
	{
		IVP_Real_Object obj0 = get_synapse(0).get_object();
		IVP_Real_Object obj1 = get_synapse(1).get_object();

		IVP_Environment env = obj0.get_environment();

		if (this.get_spawned_mindist_count() > ivp_mindist_settings.max_spawned_mindist_count)
			return;

		IVP_Compact_Ledge** sl = stackalloc IVP_Compact_Ledge*[2];
		sl[0] = null; sl[1] = null;
		IVP_Compact_Ledge** rl = stackalloc IVP_Compact_Ledge*[2];
		rl[0] = null; rl[1] = null;
		sl[1 - (int)recursive_status] = get_synapse(1 - (int)recursive_status).get_edge()->get_triangle()->get_compact_ledge();
		rl[(int)recursive_status] = get_synapse((int)recursive_status).get_edge()->get_triangle()->get_compact_ledge();

		IVP_Mindist_Manager mm = env.get_mindist_manager();

		int l = mindists.len();
		IVP_Mindist_Manager.create_exact_mindists(obj0, obj1, dist_intra, mindists, sl[0], sl[1], rl[0], rl[1], this);
		l = mindists.len() - l;
		this.change_spawned_mindist_count(l);
	}

	private void invalid_mindist_went_exact()
	{
		delete_all_children();

		IVP_Real_Object obj0 = get_synapse(0).get_object();

		IVP_Environment env = obj0.get_environment();

		IVP_Mindist_Manager mm = env.get_mindist_manager();

		mm.remove_hull_mindist(this);
		mm.insert_exact_mindist(this);

		mindist_function = IVP_MF_COLLISION;
	}

	public void rec_hull_limit_exceeded_event()
	{
		this.recalc_invalid_mindist();
		if (this.recalc_result == IVP_MDRR_OK)
		{
			if (this.get_length() > ivp_mindist_settings.friction_dist)
			{
				invalid_mindist_went_exact();
				return;
			}
		}

		IVP_Real_Object obj0 = get_synapse(0).get_object();
		IVP_Real_Object obj1 = get_synapse(1).get_object();
		IVP_DOUBLE dist0 = 0, dist1 = 0;
		IVP_Environment env = obj0.get_environment();
		env.get_range_manager().get_coll_range_intra_objects(obj0, obj1, ref dist0, ref dist1);

		env.get_statistic_manager().range_intra_exceeded++;

		this.recheck_recursive_childs(dist0 + dist1);

		IVP_Time t_now = env.get_current_time();
		obj0.get_hull_manager().update_synapse(get_synapse(0), t_now, dist0);
		obj1.get_hull_manager().update_synapse(get_synapse(1), t_now, dist1);
	}

	public void change_spawned_mindist_count(int change)
	{
		this.spawned_mindist_count += change;
		this.delegator.change_spawned_mindist_count(change);
	}

	public int get_spawned_mindist_count()
	{
		if (this.delegator.get_spawned_mindist_count() > 0)
			return this.delegator.get_spawned_mindist_count();
		else
			return this.spawned_mindist_count;
	}
}
