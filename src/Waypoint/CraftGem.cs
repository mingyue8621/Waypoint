#nullable disable warnings
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftGem(string Id, string Name, string Class, bool Support, int Colour, bool Awakened, bool Exceptional, int MaxLevel, IReadOnlyList<string> Variants, int SupportIndex = 0)
{
	public string? Zh { get; init; }

	public string LineName
	{
		get
		{
			string zh = Zh;
			if (zh == null || zh.Length <= 0)
			{
				return Name.Replace(" Support", "");
			}
			return zh.Replace("（辅）", "");
		}
	}
}
