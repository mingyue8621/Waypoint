#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftCluster(int Size, string Passives, int Min, int Max, IReadOnlyList<(int Count, string Mod)> Sockets, IReadOnlyList<CraftTheme> Themes);
