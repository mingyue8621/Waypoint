#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftAnoint(IReadOnlyList<string> Oils, string Name, string En, int GraphId, string? Mod)
{
	public string OilText => string.Join(" · ", Oils);
}
