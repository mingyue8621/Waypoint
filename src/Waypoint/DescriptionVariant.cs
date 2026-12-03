#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record DescriptionVariant(IReadOnlyList<string> When, string Text, IReadOnlyList<(string Name, int Stat)> Handlers);
