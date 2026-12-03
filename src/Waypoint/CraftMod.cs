#nullable disable warnings
using System.Collections.Generic;
using System.Linq;

namespace Waypoint;

internal sealed record CraftMod(string Id, string Name, int Generation, int Domain, int Level, IReadOnlyList<int> Families, IReadOnlyList<string> Tags, IReadOnlyList<CraftStat> Stats, IReadOnlyList<int>? WTreeTiers = null)
{
	public bool Prefix => Generation == 1;

	public bool Suffix => Generation == 2;

	public string Group => $"{Generation}/{string.Join(',', Families)}/{string.Join(',', Stats.Select((CraftStat s) => s.Id))}";
}
