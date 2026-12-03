#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftTheme(int Value, string Name, string Tag, IReadOnlyList<CraftStat> Stats, int Pool);
