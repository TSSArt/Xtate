using Xtate.Persistence;

namespace Xtate;

public class XtateApplicationOptions
{
	public bool EnableIocDebug { get; set; } = false;

	public PersistenceLevel PersistenceLevel { get; set; } = PersistenceLevel.None;
}