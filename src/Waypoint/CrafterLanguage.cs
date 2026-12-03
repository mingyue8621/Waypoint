#define TRACE
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Launcher.Core;

namespace Waypoint;

internal sealed class CrafterLanguage(CrafterCatalog catalog)
{
	private readonly Dictionary<(string Kind, string Id), string> _names = new Dictionary<(string, string), string>();

	private readonly Dictionary<(int List, uint Key), string> _words = new Dictionary<(int, uint), string>();

	private readonly Dictionary<string, StatDescription> _descriptions = new Dictionary<string, StatDescription>(StringComparer.Ordinal);

	private static IEnumerable<string> EmbeddedLanguageFile => CrafterCatalog.LanguageFileLines("zh-CN");

	public bool HasDescriptions => _descriptions.Count > 0;

	public static CrafterLanguage Load(CrafterCatalog catalog)
	{
		return Load(catalog, L.Current.Language, SettingsStore.DataDirectory);
	}

	internal static CrafterLanguage Load(CrafterCatalog catalog, string language, string dataDirectory)
	{
		string path = CrafterCatalog.PortableTablePath("crafter-ext.jsonl");
		string path2 = Path.Combine(dataDirectory, "localization", "crafter-ext.jsonl");
		string path3 = CrafterCatalog.PortableTablePath("crafter." + language + ".jsonl");
		string path4 = Path.Combine(dataDirectory, "localization", "crafter." + language + ".jsonl");
		try
		{
			IEnumerable<string> enumerable = (File.Exists(path) ? File.ReadLines(path) : (File.Exists(path2) ? File.ReadLines(path2) : EmbeddedExtLines()));
			IEnumerable<string> enumerable2 = (File.Exists(path3) ? File.ReadLines(path3) : (File.Exists(path4) ? File.ReadLines(path4) : CrafterCatalog.LanguageFileLines(language)));
			if (enumerable2.Any() || enumerable.Any())
			{
				return Parse(catalog, enumerable.Concat(enumerable2).Concat(BundledLines(language)));
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is InvalidOperationException || ex is KeyNotFoundException || ex is FormatException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			Trace.TraceWarning("Could not load item crafter translations: {0}", ex.Message);
		}
		return Parse(catalog, BundledLines(language));
	}

	private static IEnumerable<string> EmbeddedExtLines()
	{
		return CrafterCatalog.EmbeddedResourceLines("crafter-ext-full.jsonl");
	}

	private static IEnumerable<string> BundledLines(string language)
	{
		using Stream stream = typeof(CrafterLanguage).Assembly.GetManifestResourceStream("Localization/crafter." + language + ".jsonl");
		if (stream == null)
		{
			yield break;
		}
		using StreamReader reader = new StreamReader(stream);
		while (true)
		{
			string text = reader.ReadLine();
			if (text != null)
			{
				yield return text;
				continue;
			}
			break;
		}
	}

	internal static CrafterLanguage Parse(CrafterCatalog catalog, IEnumerable<string> lines)
	{
		CrafterLanguage crafterLanguage = new CrafterLanguage(catalog);
		foreach (string line in lines)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				continue;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(line);
			JsonElement rootElement = jsonDocument.RootElement;
			string text = rootElement.GetProperty("type").GetString();
			if (text == null)
			{
				continue;
			}
			switch (text.Length)
			{
			default:
				goto end_IL_0036;
			case 4:
			{
				StatDescription statDescription;
				switch (text[0])
				{
				default:
					goto end_IL_0036;
				case 'w':
					if (text == "word")
					{
						string text4 = rootElement.GetProperty("text").GetString();
						if (text4 != null && text4.Length > 0)
						{
							crafterLanguage._words.TryAdd((rootElement.GetProperty("list").GetInt32(), rootElement.GetProperty("key").GetUInt32()), text4);
						}
					}
					goto end_IL_0036;
				case 'd':
				{
					if (!(text == "desc"))
					{
						continue;
					}
					statDescription = CrafterCatalog.ParseDescription(rootElement);
					if (statDescription.Stats.Count == 0 || statDescription.Variants.Count == 0)
					{
						continue;
					}
					StatDescription statDescription2 = catalog.Description(statDescription.Stats[0]);
					if ((object)statDescription2 == null)
					{
						goto IL_02de;
					}
					if (!statDescription2.Stats.SequenceEqual(statDescription.Stats))
					{
						continue;
					}
					statDescription = statDescription with
					{
						Variants = [.. statDescription.Variants, .. statDescription2.Variants],
					};
					goto IL_02de;
				}
				case 'b':
					{
						if (text == "base")
						{
							break;
						}
						goto end_IL_0036;
					}
					IL_02de:
					foreach (string stat in statDescription.Stats)
					{
						crafterLanguage._descriptions.TryAdd(stat, statDescription);
					}
					goto end_IL_0036;
				}
				break;
			}
			case 5:
				switch (text[0])
				{
				default:
					goto end_IL_0036;
				case 'c':
					if (text == "class")
					{
						break;
					}
					goto end_IL_0036;
				case 't':
					if (text == "theme")
					{
						break;
					}
					goto end_IL_0036;
				}
				break;
			case 7:
			{
				if (!(text == "modname"))
				{
					continue;
				}
				string text2 = rootElement.GetProperty("id").GetString();
				if (text2 != null && text2.Length > 0)
				{
					string text3 = rootElement.GetProperty("name").GetString();
					if (text3 != null && text3.Length > 0)
					{
						crafterLanguage._names[("mod", text2)] = text3;
					}
				}
				goto end_IL_0036;
			}
			case 3:
				if (text == "mod")
				{
					break;
				}
				goto end_IL_0036;
			case 6:
				goto end_IL_0036;
			}
			string text5 = rootElement.GetProperty("id").GetString();
			if (text5 != null && text5.Length > 0)
			{
				string text6 = rootElement.GetProperty("name").GetString();
				if (text6 != null && text6.Length > 0)
				{
					crafterLanguage._names.TryAdd((text, text5), text6);
				}
			}
			end_IL_0036:;
		}
		return crafterLanguage;
	}

	private string Name(string kind, string id, string fallback)
	{
		return _names.GetValueOrDefault((kind, id), fallback);
	}

	public string ClassName(string id)
	{
		return Name("class", id, catalog.Classes.GetValueOrDefault(id, id));
	}

	public string BaseName(CraftBase item)
	{
		return Name("base", item.Id, item.Name);
	}

	public string ModName(CraftMod? mod)
	{
		if ((object)mod != null)
		{
			return Name("mod", mod.Id, mod.Name);
		}
		return "";
	}

	public string ThemeName(CraftTheme theme)
	{
		return Name("theme", theme.Name, theme.Name);
	}

	public string WordText(RareWord word)
	{
		return _words.GetValueOrDefault((word.List, word.Key), word.Text);
	}

	private StatDescription? Description(string stat)
	{
		return _descriptions.GetValueOrDefault(stat) ?? catalog.Description(stat);
	}

	public IReadOnlyList<string> ThemeLines(CraftTheme theme)
	{
		List<string> list = new List<string>();
		list.AddRange(from line in CrafterCatalog.ThemeStats(theme, Description)
			select L.Text("Added Small Passive Skills grant: {0}", new object[1] { line }));
		return new List<string>(list);
	}

	public IReadOnlyList<string> Lines(CraftMod mod, IReadOnlyList<int>? values = null)
	{
		return ModText.Lines(mod, Description, values);
	}

	public IReadOnlyList<string> Lines(CraftBase? item, CraftedMod crafted, CraftMod mod)
	{
		if (item?.Cluster?.Passives == mod.Id)
		{
			CraftTheme craftTheme = catalog.Theme(item, new List<CraftedMod> { crafted });
			if ((object)craftTheme != null)
			{
				IReadOnlyList<string> readOnlyList = Lines(mod, crafted.Values);
				IReadOnlyList<string> readOnlyList2 = ThemeLines(craftTheme);
				int num = 0;
				string[] array = new string[readOnlyList.Count + readOnlyList2.Count];
				foreach (string item2 in readOnlyList)
				{
					array[num] = item2;
					num++;
				}
				foreach (string item3 in readOnlyList2)
				{
					array[num] = item3;
					num++;
				}
				return new List<string>(array);
			}
		}
		return Lines(mod, crafted.Values);
	}

	public string StatLabel(CraftStat stat)
	{
		StatDescription valueOrDefault = _descriptions.GetValueOrDefault(stat.Id);
		if ((object)valueOrDefault != null)
		{
			IReadOnlyList<string> stats = valueOrDefault.Stats;
			if (stats != null && stats.Count == 1)
			{
				string text = ModText.Format(valueOrDefault, new List<(int, int)> { (stat.Min, stat.Max) });
				if (text != null && text.Length > 0)
				{
					return text.Split('\n')[0];
				}
			}
		}
		return stat.Id.Replace('_', ' ');
	}
}
