#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Waypoint;

internal static class ModText
{
	private static readonly Regex Placeholder = new Regex("\\{(\\d*)(?::([^}]*))?\\}", RegexOptions.Compiled);

	public static IReadOnlyList<string> Lines(CraftMod mod, Func<string, StatDescription?> describe, IReadOnlyList<int>? values)
	{
		List<string> list = new List<string>();
		HashSet<StatDescription> hashSet = new HashSet<StatDescription>(ReferenceEqualityComparer.Instance);
		foreach (CraftStat stat in mod.Stats)
		{
			StatDescription statDescription = describe(stat.Id);
			if ((object)statDescription == null || !hashSet.Add(statDescription))
			{
				continue;
			}
			(int, int)[] ranges = statDescription.Stats.Select(delegate(string id)
			{
				int num = IndexOf(mod, id);
				if (num < 0)
				{
					return (0, 0);
				}
				return (values != null) ? ((num >= values.Count) ? (mod.Stats[num].Min, mod.Stats[num].Max) : (values[num], values[num])) : (mod.Stats[num].Min, mod.Stats[num].Max);
			}).ToArray();
			string text = Format(statDescription, ranges);
			if (text != null && text.Length > 0)
			{
				list.AddRange(text.Split('\n'));
			}
		}
		return list;
	}

	private static int IndexOf(CraftMod mod, string stat)
	{
		for (int i = 0; i < mod.Stats.Count; i++)
		{
			if (mod.Stats[i].Id == stat)
			{
				return i;
			}
		}
		return -1;
	}

	internal static string? Format(StatDescription d, IReadOnlyList<(int Min, int Max)> ranges)
	{
		DescriptionVariant variant = d.Variants.FirstOrDefault((DescriptionVariant v) => Matches(v, ranges.Select(((int Min, int Max) r) => r.Max).ToList())) ?? d.Variants.FirstOrDefault((DescriptionVariant v) => Matches(v, ranges.Select(((int Min, int Max) r) => r.Min).ToList()));
		if ((object)variant == null)
		{
			return null;
		}
		if (variant.Handlers.Any<(string, int)>(((string Name, int Stat) h) => h.Name == "tree_expansion_jewel_passive"))
		{
			return null;
		}
		int next = 0;
		return Placeholder.Replace(variant.Text.Replace("\\n", "\n"), delegate(Match m)
		{
			int decimals;
			int num;
			if (m.Groups[1].Length <= 0)
			{
				decimals = next++;
				num = decimals;
			}
			else
			{
				num = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
			}
			int index = num;
			if (index >= ranges.Count)
			{
				return m.Value;
			}
			bool flag = m.Groups[2].Value.StartsWith('+');
			List<string> handlers = (from h in variant.Handlers
				where h.Stat == index + 1
				select h.Name).ToList();
			(int Min, int Max) tuple = ranges[index];
			int item = tuple.Min;
			int item2 = tuple.Max;
			double val = Handle(item, handlers, out var decimals2, out var fixedPoint);
			double val2 = Handle(item2, handlers, out decimals, out var _);
			double num2 = Math.Min(val, val2);
			val2 = Math.Max(val, val2);
			val = num2;
			return (val != val2) ? ((!(val >= 0.0)) ? ((!(val2 <= 0.0)) ? $"({Number(val)} to {Number(val2)})" : $"-({Number(0.0 - val2)}-{Number(0.0 - val)})") : $"{(flag ? "+" : "")}({Number(val)}-{Number(val2)})") : (((flag && val > 0.0) ? "+" : "") + Number(val));
			string Number(double v)
			{
				return v.ToString(fixedPoint ? ("F" + decimals2) : ("0." + new string('#', decimals2)), CultureInfo.InvariantCulture);
			}
		});
	}

	private static bool Matches(DescriptionVariant v, IReadOnlyList<int> values)
	{
		for (int i = 0; i < v.When.Count && i < values.Count; i++)
		{
			string text = v.When[i];
			int num = values[i];
			if (text == "#")
			{
				continue;
			}
			if (text.StartsWith('!'))
			{
				if (int.TryParse(text.Substring(1), out var result) && num == result)
				{
					return false;
				}
				continue;
			}
			int num2 = text.IndexOf('|');
			if (num2 < 0)
			{
				if (int.TryParse(text, out var result2) && num != result2)
				{
					return false;
				}
				continue;
			}
			string text2 = text.Substring(0, num2);
			string text3 = text.Substring(num2 + 1);
			if (text2 != "#" && int.TryParse(text2, out var result3) && num < result3)
			{
				return false;
			}
			if (text3 != "#" && int.TryParse(text3, out var result4) && num > result4)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>A value through the description's handlers, and how many decimals it shows (fixed: always that many).</summary>
	static double Handle(int raw, IReadOnlyList<string> handlers, out int decimals, out bool fixedPoint)
	{
		double v = raw;
		decimals = 0;
		fixedPoint = false;
		foreach (string h in handlers)
		{
			(double factor, double add, int places) = h switch
			{
				"negate" => (-1, 0, 0),
				"negate_and_double" => (-2, 0, 0),
				"double" => (2, 0, 0),
				"times_twenty" => (20, 0, 0),
				"times_one_point_five" => (1.5, 0, 1),
				"30%_of_value" => (0.3, 0, 1),
				"60%_of_value" => (0.6, 0, 1),
				"plus_two_hundred" => (1, 200, 0),
				"multiplicative_damage_modifier" => (1, 100, 0),
				"divide_by_one_hundred_and_negate" => (-0.01, 0, 2),
				"permyriad_per_minute_to_%_per_second" => (1 / 6000d, 0, 2),
				"old_leech_percent" => (0.2, 0, 2),
				"old_leech_permyriad" => (1 / 500d, 0, 2),
				"locations_to_metres" => (0.1, 0, 1),
				"deciseconds_to_seconds" => (0.1, 0, 1),
				"divide_by_twenty_then_double_0dp" => (0.1, 0, 0),
				_ when h.StartsWith("divide_by_one_hundred", StringComparison.Ordinal) => (0.01, 0, 2),
				_ when h.StartsWith("divide_by_one_thousand", StringComparison.Ordinal) => (0.001, 0, 3),
				_ when h.StartsWith("per_minute_to_per_second", StringComparison.Ordinal) => (1 / 60d, 0, 1),
				_ when h.StartsWith("milliseconds_to_seconds", StringComparison.Ordinal) => (0.001, 0, 2),
				_ when h.StartsWith("divide_by_", StringComparison.Ordinal) => (1d / Divisor(h), 0, 1),
				_ => (1, 0, 0),
			};
			v = v * factor + add;
			decimals = Math.Max(decimals, places);
			// "_0dp", "_1dp", "_2dp" fix the decimals; "_if_required" only allows them.
			if (Regex.Match(h, @"_(\d)dp(_if_required)?$") is { Success: true } dp)
			{
				decimals = int.Parse(dp.Groups[1].Value, CultureInfo.InvariantCulture);
				fixedPoint = !dp.Groups[2].Success && decimals > 0;
			}
		}
		if (decimals == 0) v = Math.Round(v, MidpointRounding.ToZero);
		return Math.Round(v, decimals);
	}

	private static double Divisor(string handler)
	{
		return handler.Substring("divide_by_".Length).Split('_')[0] switch
		{
			"two" => 2, 
			"three" => 3, 
			"four" => 4, 
			"five" => 5, 
			"six" => 6, 
			"ten" => 10, 
			"twelve" => 12, 
			"fifteen" => 15, 
			"twenty" => 20, 
			"fifty" => 50, 
			_ => 1, 
		};
	}
}
