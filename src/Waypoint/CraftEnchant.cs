#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftEnchant(string Id, IReadOnlyList<int> Values, IReadOnlyList<(int Min, int Max)> Ranges);
