#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed class CraftedCrucibleNode
{
	public string Id { get; set; } = "";

	public List<int> Values { get; set; } = new List<int>();
}
