#nullable disable warnings
using System.Collections.Generic;
using System.Linq;

namespace Waypoint;

internal sealed record ImportedItem(CraftedItem Item, string Name, IReadOnlyList<ImportLine> Lines)
{
	public IReadOnlyList<ImportLine> Unmatched
	{
		get
		{
			List<ImportLine> list = new List<ImportLine>();
			list.AddRange(Lines.Where((ImportLine l) => l.Status == ImportStatus.Unmatched));
			return new List<ImportLine>(list);
		}
	}
}
