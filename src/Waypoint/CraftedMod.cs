#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed class CraftedMod
{
	public string Id { get; set; } = "";

	public string Section { get; set; } = "explicit";

	public List<int> Values { get; set; } = new List<int>();
}
