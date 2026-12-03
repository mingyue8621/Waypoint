#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftBase(string Id, string Name, string Class, int Width, int Height, int DropLevel, IReadOnlyList<int> Requirements, int Sockets, bool Quality, IReadOnlyList<string> Implicits, IReadOnlyDictionary<string, int> Pools, IReadOnlyList<CraftEnchant> Enchants, CraftCluster? Cluster = null);
