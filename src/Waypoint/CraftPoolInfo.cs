#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftPoolInfo(string Key, string Title, IReadOnlyDictionary<string, IReadOnlyList<string>> ByClass);
