#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record StatDescription(IReadOnlyList<string> Stats, IReadOnlyList<DescriptionVariant> Variants);
