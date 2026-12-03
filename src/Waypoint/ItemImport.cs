#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Launcher.Core;

namespace Waypoint;

internal static class ItemImport
{
	internal readonly record struct Shape(string Words, double[] Numbers);

	private sealed record ModLine(int Number, string Text, Shape Shape, string? Range, int Block, bool Implicit, bool Crafted, bool Enchant, string? Affix, string? Kind);

	private sealed record Candidate(CraftMod Mod, int[] Values, double Distance, bool Outside, int Rank, int Count, List<Shape> Window, bool Ranges);

	private static readonly Regex Number = new Regex("[+-]?\\d+(?:\\.\\d+)?", RegexOptions.Compiled);

	private static readonly Regex Range = new Regex("([+-]?)\\((-?\\d+(?:\\.\\d+)?)-(-?\\d+(?:\\.\\d+)?)\\)", RegexOptions.Compiled);

	private static readonly Regex Tag = new Regex("^\\{([^}]*)\\}", RegexOptions.Compiled);

	private static readonly Regex Field = new Regex("^([A-Za-z][A-Za-z ]*):\\s*(.*)$", RegexOptions.Compiled);

	private static readonly Regex Header = new Regex("^\\{\\s*(?<kind>[^\"(—}]+?)\\s*(?:\"(?<affix>[^\"]*)\")?\\s*(?:\\((?<grade>[^)]*)\\))?\\s*(?:—[^}]*)?\\}$", RegexOptions.Compiled);

	private static readonly Regex GameValue = new Regex("([+-]?)(\\d+(?:\\.\\d+)?)\\((-?\\d+(?:\\.\\d+)?)(?:-(-?\\d+(?:\\.\\d+)?))?\\)", RegexOptions.Compiled);

	private static readonly Regex Marker = new Regex("\\s+\\((implicit|crafted|enchant|fractured|scourge)\\)$", RegexOptions.Compiled);

	private static readonly string[] Influences = new string[6] { "shaper", "elder", "crusader", "redeemer", "hunter", "warlord" };

	private static readonly string[] Instructions = new string[5] { "Right click", "Place into", "Note:", "Travel to", "Can only" };

	private static readonly Lock IndexLock = new Lock();

	private static (CrafterCatalog Catalog, Dictionary<string, List<(CraftMod, int)>> Index)? _index;

	private static string NoItem => L.Text("This is not an item: copy one with Ctrl+C in Path of Building or in the game.", Array.Empty<object>());

	public static ImportedItem Read(string text, CrafterCatalog catalog)
	{
		string[] source = text.ReplaceLineEndings("\n").Split('\n');
		(ImportStatus Status, string? Note)[] notes = new(ImportStatus, string)[source.Length];
		int i;
		for (i = 0; i < source.Length && Line(i).Length == 0; i++)
		{
		}
		if (i >= source.Length)
		{
			throw new ImportException(NoItem);
		}
		bool game = Line(i).StartsWith("Item Class:", StringComparison.OrdinalIgnoreCase) || source.Any((string l) => l.Trim() == "--------");
		if (Line(i).StartsWith("Item Class:", StringComparison.OrdinalIgnoreCase))
		{
			Note(i++, ImportStatus.Used, L.Text("Item class", Array.Empty<object>()));
		}
		string text2 = "unique";
		if (i < source.Length && Line(i).StartsWith("Rarity:", StringComparison.OrdinalIgnoreCase))
		{
			text2 = Line(i).Substring("Rarity:".Length).Trim().ToLowerInvariant();
			Note(i++, ImportStatus.Used, L.Text("Rarity", Array.Empty<object>()));
		}
		else if (game)
		{
			throw new ImportException(NoItem, i);
		}
		if (i >= source.Length)
		{
			throw new ImportException(NoItem);
		}
		bool flag;
		switch (text2)
		{
		case "normal":
		case "magic":
		case "rare":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			flag = ((text2 == "unique" || text2 == "relic") ? true : false);
			throw flag ? new ImportException(L.Text("{0} is a unique: the crafter makes normal, magic and rare items.", new object[1] { Line(i) }), i) : new ImportException(NoItem, i - 1);
		}
		string text3 = "";
		if (text2 == "rare" && i + 1 < source.Length)
		{
			text3 = Line(i);
			Note(i++, ImportStatus.Used, L.Text("Name", Array.Empty<object>()));
		}
		string text4 = Line(i);
		CraftBase b = FindBase(catalog, text4) ?? throw new ImportException(L.Text("This Gateway has no base for \"{0}\".", new object[1] { text4 }), i);
		Note(i++, ImportStatus.Used, L.Text("Base: {0}", new object[1] { b.Name }));
		CraftedItem item = new CraftedItem
		{
			Base = b.Id,
			Rarity = text2,
			Sockets = null
		};
		Dictionary<string, (double Range, int Line)> ids = new Dictionary<string, (double, int)>(StringComparer.Ordinal);
		List<ModLine> list = new List<ModLine>();
		int levelGiven = 0;
		if (game)
		{
			bool flag2 = false;
			bool flag3 = false;
			int num = -1;
			string text5 = null;
			string affix = null;
			for (; i < source.Length; i++)
			{
				string line = Line(i);
				if (line.Length == 0)
				{
					continue;
				}
				if (line == "--------")
				{
					flag2 |= flag3;
					text5 = (affix = null);
					continue;
				}
				Match match = Header.Match(line);
				if (match != null && match.Success)
				{
					flag2 = true;
					num++;
					text5 = match.Groups["kind"].Value;
					affix = (match.Groups["affix"].Success ? match.Groups["affix"].Value : null);
				}
				else if (!flag2)
				{
					if (Take(i, line) && line.StartsWith("Item Level:", StringComparison.OrdinalIgnoreCase))
					{
						flag3 = true;
					}
				}
				else if ((!line.StartsWith('(') || !line.EndsWith(')')) && !Instructions.Any((string s) => line.StartsWith(s, StringComparison.OrdinalIgnoreCase)) && !Take(i, line))
				{
					bool flag4 = text5?.Contains("Implicit", StringComparison.OrdinalIgnoreCase) ?? false;
					bool flag5 = text5?.Contains("Crafted", StringComparison.OrdinalIgnoreCase) ?? false;
					bool flag6 = text5?.Contains("Enchant", StringComparison.OrdinalIgnoreCase) ?? false;
					Match match2 = Marker.Match(line);
					if (match2 != null && match2.Success)
					{
						line = line.Substring(0, match2.Index);
						flag4 |= match2.Groups[1].Value == "implicit";
						flag5 |= match2.Groups[1].Value == "crafted";
						flag6 |= match2.Groups[1].Value == "enchant";
					}
					string text6 = GameValue.Replace(line, (Match match4) => match4.Groups[1].Value + match4.Groups[2].Value);
					string range = (GameValue.IsMatch(line) ? GameValue.Replace(line, (Match match4) => match4.Groups[1].Value + (match4.Groups[4].Success ? $"({match4.Groups[3].Value}-{match4.Groups[4].Value})" : match4.Groups[3].Value)) : null);
					list.Add(new ModLine(i, text6, ShapeOf(text6), range, (text5 == null) ? (-1) : num, flag4, flag5, flag6, affix, text5));
				}
			}
		}
		else
		{
			int num2 = -1;
			int num3 = 0;
			for (; i < source.Length; i++)
			{
				string text7 = Line(i);
				if (text7.Length == 0)
				{
					continue;
				}
				if (num2 < 0)
				{
					Match match3 = Field.Match(text7);
					if (match3 != null && match3.Success && match3.Groups[1].Value == "Implicits")
					{
						num2 = Math.Max(0, Int(match3.Groups[2].Value));
					}
					else
					{
						Take(i, text7);
					}
				}
				else if (State(text7) != null)
				{
					Take(i, text7);
				}
				else
				{
					(double? Range, string Text) tuple = Tags(text7, out var crafted, out var enchant);
					double? item2 = tuple.Range;
					string item3 = tuple.Text;
					item3 = Rolled(item3, item2 ?? 0.5);
					bool flag7 = num3++ < num2;
					list.Add(new ModLine(i, item3, ShapeOf(item3), null, -1, flag7, crafted, enchant || (flag7 & crafted), null, null));
				}
			}
			if (num2 < 0)
			{
				throw new ImportException(NoItem);
			}
		}
		List<CraftedMod> enchants = (from craftedMod2 in catalog.NewMods(b)
			where craftedMod2.Section == "enchant"
			select craftedMod2).ToList();
		List<ModLine> enchantLines = list.Where((ModLine l) => l.Enchant).ToList();
		foreach (CraftedMod item8 in enchants)
		{
			CraftMod valueOrDefault = catalog.Mods.GetValueOrDefault(item8.Id);
			if ((object)valueOrDefault != null)
			{
				(ModLine, List<int>)? tuple2 = Worded(catalog, b, item8, valueOrDefault, enchantLines);
				if (tuple2.HasValue)
				{
					(ModLine, List<int>) valueOrDefault2 = tuple2.GetValueOrDefault();
					ModLine item4 = valueOrDefault2.Item1;
					List<int> item5 = valueOrDefault2.Item2;
					item8.Values = item5;
					enchantLines.Remove(item4);
					Note(item4.Number, ImportStatus.Mod, Describe(valueOrDefault, outside: false));
				}
			}
		}
		CraftCluster cluster = b.Cluster;
		if ((object)cluster != null)
		{
			int num4 = catalog.ThemeIndex(b);
			if (num4 >= 0)
			{
				CraftedMod craftedMod = enchants.FirstOrDefault((CraftedMod e) => e.Id == cluster.Passives);
				if (craftedMod != null && num4 < craftedMod.Values.Count)
				{
					foreach (CraftTheme theme in cluster.Themes)
					{
						List<ModLine> list2 = catalog.ThemeLines(theme).Select(Reads).ToList();
						if (list2.Count == 0 || list2.Any((ModLine l) => (object)l == null))
						{
							continue;
						}
						craftedMod.Values[num4] = theme.Value;
						foreach (ModLine item9 in list2.OfType<ModLine>())
						{
							enchantLines.Remove(item9);
							Note(item9.Number, ImportStatus.Mod, theme.Name);
						}
						break;
					}
				}
			}
			int num5 = enchants.FindIndex((CraftedMod e) => cluster.Sockets.Any<(int, string)>(((int Count, string Mod) s) => s.Mod == e.Id));
			foreach (var socket in cluster.Sockets)
			{
				string item6 = socket.Mod;
				if (num5 < 0 || !(enchants[num5].Id != item6))
				{
					continue;
				}
				CraftMod valueOrDefault3 = catalog.Mods.GetValueOrDefault(item6);
				if ((object)valueOrDefault3 == null)
				{
					continue;
				}
				List<int> values = valueOrDefault3.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToList();
				List<string> list3 = (from l in catalog.Lines(valueOrDefault3, values)
					where l.Length > 0
					select l).ToList();
				if (list3 == null || list3.Count != 1)
				{
					continue;
				}
				string text8 = list3[0];
				if (text8 != null)
				{
					ModLine modLine = Reads(text8);
					if ((object)modLine != null)
					{
						enchants[num5] = new CraftedMod
						{
							Id = item6,
							Section = "enchant",
							Values = values
						};
						enchantLines.Remove(modLine);
						Note(modLine.Number, ImportStatus.Mod, Describe(valueOrDefault3, outside: false));
					}
				}
			}
		}
		List<CraftedMod> list4 = new List<CraftedMod>();
		Dictionary<string, HashSet<string>> pools = b.Pools.ToDictionary<KeyValuePair<string, int>, string, HashSet<string>>((KeyValuePair<string, int> p) => p.Key, (KeyValuePair<string, int> p) => (from craftMod in catalog.Pool(b, p.Key, enchants)
			select craftMod.Id).ToHashSet<string>(StringComparer.Ordinal));
		HashSet<string> baseImplicits = b.Implicits.ToHashSet<string>(StringComparer.Ordinal);
		Match(catalog, list.Where((ModLine l) => l.Implicit && Left(l)).ToList(), "implicit", list4, Note, delegate(CraftMod mod, ModLine line2)
		{
			int num8;
			if (baseImplicits.Contains(mod.Id))
			{
				num8 = 1;
			}
			else
			{
				int num9;
				if (Pool("corrupted").Contains(mod.Id))
				{
					num9 = 2;
				}
				else
				{
					int num10;
					if (Pool("eldritch").Contains(mod.Id))
					{
						num10 = 3;
					}
					else
					{
						int generation = mod.Generation;
						bool flag8 = ((generation == 3 || generation == 5 || (uint)(generation - 28) <= 1u) ? true : false);
						num10 = (flag8 ? 4 : 5);
					}
					num9 = num10;
				}
				num8 = num9;
			}
			return num8 + Hint(mod, line2);
		});
		Match(catalog, list.Where((ModLine l) => !l.Implicit && Left(l)).ToList(), "explicit", list4, Note, delegate(CraftMod mod, ModLine modLine2)
		{
			int num8;
			if (ids.ContainsKey(mod.Id))
			{
				num8 = 0;
			}
			else
			{
				int num9;
				if (modLine2.Crafted && Pool("crafted").Contains(mod.Id))
				{
					num9 = 1;
				}
				else
				{
					int num10;
					if (Pool("pool").Contains(mod.Id))
					{
						num10 = 2;
					}
					else
					{
						int num11;
						if (Pool("crafted").Contains(mod.Id))
						{
							num11 = 3;
						}
						else
						{
							int num12;
							if (Influences.Any((string key2) => Pool(key2).Contains(mod.Id)))
							{
								num12 = 4;
							}
							else
							{
								int generation = mod.Generation;
								bool flag8 = (uint)(generation - 1) <= 1u;
								num12 = (flag8 ? 5 : 6);
							}
							num11 = num12;
						}
						num10 = num11;
					}
					num9 = num10;
				}
				num8 = num9;
			}
			return num8 + Hint(mod, modLine2);
		});
		foreach (CraftedMod item10 in list4)
		{
			ids.Remove(item10.Id);
		}
		foreach (KeyValuePair<string, (double, int)> item11 in ids)
		{
			item11.Deconstruct(out var key, out var value);
			(double, int) tuple3 = value;
			string text9 = key;
			double range2 = tuple3.Item1;
			int item7 = tuple3.Item2;
			CraftMod valueOrDefault4 = catalog.Mods.GetValueOrDefault(text9);
			if ((object)valueOrDefault4 == null)
			{
				Note(item7, ImportStatus.Unmatched, L.Text("This Gateway has no modifier {0}", new object[1] { text9 }));
				continue;
			}
			list4.Add(new CraftedMod
			{
				Id = text9,
				Values = valueOrDefault4.Stats.Select((CraftStat s) => (int)Math.Round((double)s.Min + range2 * (double)(s.Max - s.Min))).ToList()
			});
			Note(item7, ImportStatus.Mod, Describe(valueOrDefault4, outside: false));
		}
		foreach (CraftedMod m in list4.Where((CraftedMod craftedMod2) => craftedMod2.Section == "explicit" && !Pool("pool").Contains(craftedMod2.Id)))
		{
			string text10 = Influences.FirstOrDefault((string key2) => Pool(key2).Contains(m.Id));
			if (text10 != null && !item.States.Contains(text10))
			{
				item.States.Add(text10);
			}
		}
		CraftedItem craftedItem = item;
		List<CraftedMod> list5 = enchants;
		List<CraftedMod> list6 = list4;
		int num6 = list5.Count + list6.Count;
		List<CraftedMod> list7 = new List<CraftedMod>(num6);
		CollectionsMarshal.SetCount(list7, num6);
		Span<CraftedMod> span = CollectionsMarshal.AsSpan(list7);
		int num7 = 0;
		Span<CraftedMod> span2 = CollectionsMarshal.AsSpan(list5);
		span2.CopyTo(span.Slice(num7, span2.Length));
		num7 += span2.Length;
		Span<CraftedMod> span3 = CollectionsMarshal.AsSpan(list6);
		span3.CopyTo(span.Slice(num7, span3.Length));
		num7 += span3.Length;
		craftedItem.Mods = list7;
		int val = list4.Select((CraftedMod craftedMod2) => catalog.Mods.GetValueOrDefault(craftedMod2.Id)?.Level ?? 1).DefaultIfEmpty(1).Max();
		item.ItemLevel = ((levelGiven > 0) ? levelGiven : Math.Clamp(Math.Max(item.ItemLevel, val), 1, 100));
		if (text2 == "rare" && text3.Length > 0)
		{
			item.Label = text3;
			item.Name = RareName(catalog, text3);
		}
		List<ImportLine> lines = (from num8 in Enumerable.Range(0, source.Length)
			where Line(num8).Length > 0
			select new ImportLine(num8, source[num8].TrimEnd(), notes[num8].Status, notes[num8].Note ?? "")).ToList();
		return new ImportedItem(item, (text3.Length > 0) ? text3 : text4, lines);
		static int Hint(CraftMod mod, ModLine modLine2)
		{
			string affix2 = modLine2.Affix;
			int num8 = ((affix2 != null && affix2.Length > 0 && !string.Equals(affix2, mod.Name, StringComparison.OrdinalIgnoreCase)) ? 20 : 0);
			string kind = modLine2.Kind;
			return num8 + ((kind != null && ((kind.Contains("Prefix", StringComparison.Ordinal) && !mod.Prefix) || (kind.Contains("Suffix", StringComparison.Ordinal) && !mod.Suffix))) ? 20 : 0);
		}
		bool Left(ModLine l)
		{
			if (l.Enchant)
			{
				return enchantLines.Contains(l);
			}
			return true;
		}
		string Line(int num8)
		{
			return source[num8].Trim();
		}
		void Note(int num8, ImportStatus status, string note = "")
		{
			notes[num8] = (Status: status, Note: note);
		}
		HashSet<string> Pool(string key2)
		{
			return pools.GetValueOrDefault(key2) ?? new HashSet<string>();
		}
		ModLine? Reads(string b2)
		{
			return enchantLines.FirstOrDefault((ModLine l) => string.Equals(l.Text.Trim(), b2, StringComparison.OrdinalIgnoreCase));
		}
		bool Take(int num8, string text12)
		{
			string text11 = State(text12);
			if (text11 != null)
			{
				if (!item.States.Contains(text11))
				{
					item.States.Add(text11);
				}
				Note(num8, ImportStatus.Used, L.Text("State", Array.Empty<object>()));
				return true;
			}
			if (text12.Equals("Unidentified", StringComparison.OrdinalIgnoreCase))
			{
				item.Identified = false;
				Note(num8, ImportStatus.Used, L.Text("State", Array.Empty<object>()));
				return true;
			}
			Match match4 = Field.Match(text12);
			if (match4 == null || !match4.Success)
			{
				return false;
			}
			string text13 = match4.Groups[2].Value.Trim();
			switch (match4.Groups[1].Value)
			{
			case "Item Level":
				levelGiven = Math.Clamp(Int(text13), 1, 100);
				Note(num8, ImportStatus.Used, L.Text("Item level {0}", new object[1] { levelGiven }));
				return true;
			case "Quality":
				item.Quality = Math.Clamp(Int(text13), 0, 30);
				Note(num8, ImportStatus.Used, L.Text("Quality {0}", new object[1] { item.Quality }));
				return true;
			case "Sockets":
				item.Sockets = string.Concat(text13.ToUpperInvariant().Where(delegate(char c)
				{
					switch (c)
					{
					case ' ':
					case '-':
					case 'B':
					case 'G':
					case 'R':
					case 'W':
						return true;
					default:
						return false;
					}
				})).Trim();
				Note(num8, ImportStatus.Used, L.Text("Sockets", Array.Empty<object>()));
				return true;
			case "Prefix":
			case "Suffix":
				if (!game && text13 != "None")
				{
					var (num9, key2) = Tags(text13, out var _, out var _);
					ids[key2] = (num9 ?? 0.5, num8);
					Note(num8, ImportStatus.Used, L.Text("Modifier Id", Array.Empty<object>()));
					return true;
				}
				break;
			}
			return false;
		}
	}

	private static (ModLine Line, List<int> Values)? Worded(CrafterCatalog catalog, CraftBase b, CraftedMod enchant, CraftMod mod, List<ModLine> lines)
	{
		List<List<int>> list = new List<List<int>> { enchant.Values };
		for (int s = 0; s < enchant.Values.Count && s < mod.Stats.Count; s++)
		{
			(int Min, int Max) tuple = CrafterCatalog.Range(b, enchant, mod, s);
			int item = tuple.Min;
			int item2 = tuple.Max;
			int v;
			for (v = item; v <= item2; v++)
			{
				if (item2 - item > 100)
				{
					break;
				}
				if (v != enchant.Values[s])
				{
					list.Add(enchant.Values.Select((int old, int i) => (i != s) ? old : v).ToList());
				}
			}
		}
		foreach (List<int> item3 in list)
		{
			List<string> list2 = (from l in catalog.Lines(mod, item3)
				where l.Length > 0
				select l).ToList();
			if (list2 != null && list2.Count == 1)
			{
				string line = list2[0];
				Shape shape = ShapeOf(line);
				ModLine modLine = lines.FirstOrDefault((ModLine l) => Same(shape, l.Shape) && shape.Numbers.SequenceEqual(l.Shape.Numbers));
				if ((object)modLine != null)
				{
					return (modLine, item3);
				}
			}
		}
		return null;
	}

	private static int Int(string value)
	{
		Match match = Number.Match(value);
		if (match == null || !match.Success || !int.TryParse(match.Value.TrimStart('+'), out var result))
		{
			return 0;
		}
		return result;
	}

	private static string Describe(CraftMod mod, bool outside)
	{
		return string.Join(" · ", new string[3]
		{
			mod.Name,
			mod.Id,
			outside ? L.Text("values outside its tier", Array.Empty<object>()) : ""
		}.Where((string s) => s.Length > 0));
	}

	private static string? State(string line)
	{
		string text;
		if (!line.EndsWith(" Item", StringComparison.OrdinalIgnoreCase))
		{
			text = line;
		}
		else
		{
			int length = " Item".Length;
			text = line.Substring(0, line.Length - length);
		}
		string text2 = text;
		text2 = text2.ToLowerInvariant();
		bool flag;
		switch (text2)
		{
		case "corrupted":
		case "mirrored":
		case "split":
		case "synthesised":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag && !Influences.Contains(text2))
		{
			return null;
		}
		return text2;
	}

	private static CraftBase? FindBase(CrafterCatalog catalog, string line)
	{
		string[] array = new string[2] { "Superior ", "Synthesised " };
		foreach (string text in array)
		{
			if (line.StartsWith(text, StringComparison.OrdinalIgnoreCase))
			{
				line = line.Substring(text.Length);
			}
		}
		return catalog.Bases.FirstOrDefault((CraftBase b) => string.Equals(b.Name, line, StringComparison.OrdinalIgnoreCase)) ?? (from b in catalog.Bases
			where Regex.IsMatch(line, "(^|\\s)" + Regex.Escape(b.Name) + "($|\\s)", RegexOptions.IgnoreCase)
			orderby b.Name.Length descending
			select b).FirstOrDefault();
	}

	private static List<uint>? RareName(CrafterCatalog catalog, string name)
	{
		foreach (RareWord first in catalog.Words.Where((RareWord w) => w.List == 1 && name.StartsWith(w.Text, StringComparison.OrdinalIgnoreCase)))
		{
			RareWord rareWord = catalog.Words.FirstOrDefault((RareWord w) => w.List == 2 && string.Equals(first.Text + w.Text, name, StringComparison.OrdinalIgnoreCase));
			if ((object)rareWord != null)
			{
				int num = 2;
				List<uint> list = new List<uint>(num);
				CollectionsMarshal.SetCount(list, num);
				Span<uint> span = CollectionsMarshal.AsSpan(list);
				span[0] = first.Key;
				span[1] = rareWord.Key;
				return list;
			}
		}
		return null;
	}

	private static (double? Range, string Text) Tags(string line, out bool crafted, out bool enchant)
	{
		double? item = null;
		crafted = (enchant = false);
		while (true)
		{
			Match match = Tag.Match(line);
			if (match == null || !match.Success)
			{
				break;
			}
			string value = match.Groups[1].Value;
			if (value.StartsWith("range:", StringComparison.Ordinal) && double.TryParse(value.Substring(6), CultureInfo.InvariantCulture, out var result))
			{
				item = result;
			}
			else if (value == "crafted")
			{
				crafted = true;
			}
			else if (value == "enchant")
			{
				enchant = true;
			}
			line = line.Substring(match.Length);
		}
		return (Range: item, Text: line.Trim());
	}

	internal static string Rolled(string line, double range)
	{
		return Range.Replace(line, delegate(Match m)
		{
			double num = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
			double num2 = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
			double num3 = num + range * (num2 - num);
			if (m.Groups[1].Value == "-")
			{
				num3 = 0.0 - num3;
			}
			string text = num3.ToString("0.##", CultureInfo.InvariantCulture);
			return (!(m.Groups[1].Value == "+") || !(num3 > 0.0)) ? text : ("+" + text);
		});
	}

	internal static Shape ShapeOf(string line)
	{
		List<double> numbers = new List<double>();
		return new Shape(Number.Replace(line, delegate(Match m)
		{
			numbers.Add(double.Parse(m.Value.TrimStart('+'), CultureInfo.InvariantCulture));
			return "#";
		}), numbers.ToArray());
	}

	private static bool Same(Shape a, Shape b)
	{
		if (a.Numbers.Length == b.Numbers.Length)
		{
			return string.Equals(a.Words, b.Words, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static bool SameRanges(CrafterCatalog catalog, CraftMod mod, List<ModLine> window)
	{
		if (window.Any((ModLine l) => l.Range == null))
		{
			return false;
		}
		return (from l in catalog.Lines(mod)
			where l.Length > 0
			select l.ToLowerInvariant()).Order<string>(StringComparer.Ordinal).SequenceEqual(window.Select((ModLine l) => l.Range.ToLowerInvariant()).Order<string>(StringComparer.Ordinal));
	}

	private static void Match(CrafterCatalog catalog, List<ModLine> lines, string section, List<CraftedMod> into, Action<int, ImportStatus, string> note, Func<CraftMod, ModLine, int> rank)
	{
		Dictionary<string, List<(CraftMod, int)>> dictionary = IndexOf(catalog);
		int num = 0;
		while (num < lines.Count)
		{
			ModLine line = lines[num];
			int num2 = ((line.Block >= 0) ? lines.Skip(num).TakeWhile((ModLine l) => l.Block == line.Block).Count() : 0);
			List<Candidate> list = new List<Candidate>();
			foreach (var (craftMod, num3) in (IEnumerable<(CraftMod, int)>)(line.Enchant ? new List<(CraftMod, int)>() : dictionary.GetValueOrDefault(line.Shape.Words.ToLowerInvariant(), new List<(CraftMod, int)>())))
			{
				if (!((num2 > 0) ? (num3 != num2) : (num + num3 > lines.Count)))
				{
					List<ModLine> range = lines.GetRange(num, num3);
					List<Shape> list2 = range.Select((ModLine l) => l.Shape).ToList();
					var (values, num4) = Solve(catalog, craftMod, list2, craftMod.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToArray(), 0);
					if (!double.IsInfinity(num4))
					{
						list.Add(new Candidate(craftMod, values, num4, Outside: false, rank(craftMod, line), num3, list2, SameRanges(catalog, craftMod, range)));
					}
				}
			}
			if (list.Any((Candidate f) => f.Ranges))
			{
				list.RemoveAll((Candidate f) => !f.Ranges);
			}
			if (list.Count > 0 && list.Min((Candidate f) => f.Distance) >= 1.0)
			{
				foreach (Candidate item in list.OrderBy((Candidate f) => (Rank: f.Rank, -f.Count)).ToList())
				{
					int wider = (int)Math.Min(1000000.0, item.Window.SelectMany((Shape w) => w.Numbers).Select(Math.Abs).DefaultIfEmpty(0.0)
						.Max() * 1000.0 + 100.0);
					var (values2, num5) = Solve(catalog, item.Mod, item.Window, item.Values.ToArray(), wider);
					if (num5 < item.Distance)
					{
						list.Add(item with
						{
							Values = values2,
							Distance = num5,
							Outside = true
						});
					}
					if (num5 == 0.0)
					{
						break;
					}
				}
			}
			if (list.Count == 0)
			{
				for (int num6 = 0; num6 < Math.Max(1, num2); num6++)
				{
					note(lines[num + num6].Number, ImportStatus.Unmatched, line.Enchant ? L.Text("The crafter makes no enchantments", Array.Empty<object>()) : L.Text("No modifier is worded like this", Array.Empty<object>()));
				}
				num += Math.Max(1, num2);
				continue;
			}
			Candidate candidate = list.MinBy((Candidate f) => (Distance: f.Distance, Outside: f.Outside, Rank: f.Rank, -f.Count));
			into.Add(new CraftedMod
			{
				Id = candidate.Mod.Id,
				Section = section,
				Values = candidate.Values.ToList()
			});
			for (int num7 = 0; num7 < candidate.Count; num7++)
			{
				note(lines[num + num7].Number, ImportStatus.Mod, Describe(candidate.Mod, candidate.Outside));
			}
			num += candidate.Count;
		}
	}

	private static (int[] Values, double Distance) Solve(CrafterCatalog catalog, CraftMod mod, IReadOnlyList<Shape> lines, int[] values, int wider)
	{
		double num = Distance(catalog, mod, values, lines);
		for (int i = 0; i < 2; i++)
		{
			if (!(num > 0.0))
			{
				break;
			}
			for (int j = 0; j < values.Length; j++)
			{
				if (!(num > 0.0))
				{
					break;
				}
				int num2 = Math.Min(mod.Stats[j].Min, mod.Stats[j].Max) - wider;
				int num3 = Math.Max(mod.Stats[j].Min, mod.Stats[j].Max) + wider;
				int num4 = Math.Max(1, (num3 - num2) / 500);
				while (true)
				{
					int num5 = values[j];
					for (int k = Math.Max(num2, num5 - num4 * 500); k <= Math.Min(num3, num5 + num4 * 500); k += num4)
					{
						values[j] = k;
						double num6 = Distance(catalog, mod, values, lines);
						if (num6 < num)
						{
							num = num6;
							num5 = k;
						}
					}
					values[j] = num5;
					if (num4 == 1)
					{
						break;
					}
					num4 = Math.Max(1, num4 / 10);
				}
			}
		}
		return (Values: values, Distance: num);
	}

	private static double Distance(CrafterCatalog catalog, CraftMod mod, int[] values, IReadOnlyList<Shape> lines)
	{
		List<string> list = (from l in catalog.Lines(mod, values)
			where l.Length > 0
			select l).ToList();
		if (list.Count != lines.Count)
		{
			return double.PositiveInfinity;
		}
		bool[] used = new bool[lines.Count];
		double num = 0.0;
		foreach (string item in list)
		{
			Shape shape = ShapeOf(item);
			int num2 = Enumerable.Range(0, lines.Count).FirstOrDefault((int i) => !used[i] && Same(shape, lines[i]), -1);
			if (num2 < 0)
			{
				return double.PositiveInfinity;
			}
			used[num2] = true;
			for (int num3 = 0; num3 < shape.Numbers.Length; num3++)
			{
				num += Math.Abs(shape.Numbers[num3] - lines[num2].Numbers[num3]);
			}
		}
		return num;
	}

	private static Dictionary<string, List<(CraftMod Mod, int Count)>> IndexOf(CrafterCatalog catalog)
	{
		using (IndexLock.EnterScope())
		{
			(CrafterCatalog, Dictionary<string, List<(CraftMod, int)>>)? index = _index;
			if (index.HasValue)
			{
				(CrafterCatalog, Dictionary<string, List<(CraftMod, int)>>) valueOrDefault = index.GetValueOrDefault();
				if (valueOrDefault.Item1 == catalog)
				{
					return valueOrDefault.Item2;
				}
			}
			Dictionary<string, List<(CraftMod, int)>> dictionary = new Dictionary<string, List<(CraftMod, int)>>(StringComparer.Ordinal);
			foreach (CraftMod value2 in catalog.Mods.Values)
			{
				HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
				int[][] array = new int[2][]
				{
					value2.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToArray(),
					value2.Stats.Select((CraftStat s) => Math.Min(s.Min, s.Max)).ToArray()
				};
				foreach (int[] values in array)
				{
					List<string> list = (from l in catalog.Lines(value2, values)
						where l.Length > 0
						select l).ToList();
					foreach (string item in list)
					{
						string text = ShapeOf(item).Words.ToLowerInvariant();
						if (hashSet.Add(text))
						{
							if (!dictionary.TryGetValue(text, out var value))
							{
								value = (dictionary[text] = new List<(CraftMod, int)>());
							}
							value.Add((value2, list.Count));
						}
					}
				}
			}
			_index = (catalog, dictionary);
			return dictionary;
		}
	}
}
