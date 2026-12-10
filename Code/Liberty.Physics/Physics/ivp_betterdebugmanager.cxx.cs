
namespace Liberty.Physics;

public partial class IVP_BetterDebugmanager
{
	public IVP_BOOL is_debug_enabled(IVP_DEBUG_CLASS class_id)
	{
		if (class_id >= IVP_DEBUG_MAX_N_CLASSES)
		{
			return (IVP_FALSE);
		}
		if (this.flag_list[(int)class_id] == 0 || this.initialized == 0)
		{
			return (IVP_FALSE);
		}
		return (IVP_TRUE);
	}

	public void dprint(IVP_DEBUG_CLASS class_id, string text)
	{
		this.output_function(class_id, text);

		return;
	}

	public virtual void output_function(IVP_DEBUG_CLASS class_id, string @string)
	{
		IvpLog.Info(@string);
		return;
	}

	public IVP_BetterDebugmanager()
	{
		int x;
		for (x = 0; x < (int)IVP_DEBUG_MAX_N_CLASSES; x++)
		{
			this.flag_list[x] = 0;
		}
		this.initialized = 1;

		return;
	}
}

public static partial class ivp_betterdebugmanager
{
	public static readonly IVP_BetterDebugmanager ivp_debugmanager = new IVP_BetterDebugmanager();
}
