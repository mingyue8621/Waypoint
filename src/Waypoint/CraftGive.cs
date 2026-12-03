#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftGive(string Id, string Name, string Class, int MaxStack, int DropLevel, IReadOnlyList<int> Requirements)
{
	public string? Zh { get; init; }
}
