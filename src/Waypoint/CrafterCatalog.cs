#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Threading.Tasks;
using Launcher.Core;

namespace Waypoint;

internal sealed class CrafterCatalog
{
	private readonly Dictionary<string, StatDescription> _descriptions;

	private readonly Dictionary<int, Dictionary<string, int>> _tiers = new Dictionary<int, Dictionary<string, int>>();

	private static CrafterCatalog? _loaded;

	public const string ThemeStat = "local_jewel_expansion_passive_node_index";

	public IReadOnlyDictionary<string, string> Classes { get; }

	public IReadOnlyList<CraftBase> Bases { get; }

	public IReadOnlyDictionary<string, CraftMod> Mods { get; }

	public IReadOnlyDictionary<int, IReadOnlyList<CraftMod>> Pools { get; }

	public IReadOnlyList<RareWord> Words { get; }

	public IReadOnlyDictionary<string, CraftPoolInfo> ModPools { get; } = new Dictionary<string, CraftPoolInfo>();

	public IReadOnlyList<CraftUnique> Uniques { get; } = Array.Empty<CraftUnique>();

	public IReadOnlyDictionary<string, IReadOnlyList<string>> UniquePools { get; } = new Dictionary<string, IReadOnlyList<string>>();

	public IReadOnlyDictionary<string, IReadOnlyList<CraftAnoint>> Anoints { get; } = new Dictionary<string, IReadOnlyList<CraftAnoint>>();

	public IReadOnlyList<CraftGem> Gems { get; internal set; } = Array.Empty<CraftGem>();

	public IReadOnlyList<CraftGive> Gives { get; internal set; } = Array.Empty<CraftGive>();

	public DateTime Built { get; private set; }

	private static string NoCrafter => L.Text("This checkout's Gateway has no item crafter yet: update LocalExile, then play or start the servers once to build it.", Array.Empty<object>());

	public IReadOnlyList<CraftMod> UniquePool(CraftUnique unique)
	{
		IReadOnlyList<string> readOnlyList2;
		if (unique.RandomMods.Count <= 0)
		{
			string randomPool = unique.RandomPool;
			if (randomPool == null || !UniquePools.TryGetValue(randomPool, out IReadOnlyList<string> value))
			{
				IReadOnlyList<string> readOnlyList = Array.Empty<string>();
				readOnlyList2 = readOnlyList;
			}
			else
			{
				readOnlyList2 = value;
			}
		}
		else
		{
			readOnlyList2 = unique.RandomMods;
		}
		IReadOnlyList<string> source = readOnlyList2;
		List<CraftMod> list = new List<CraftMod>();
		list.AddRange(source.Select((string id) => Mods.GetValueOrDefault(id)).OfType<CraftMod>());
		return new List<CraftMod>(list);
	}

	public List<CraftedMod> RandomMods(CraftUnique unique, CraftBase? rbase)
	{
		return (from m in UniquePool(unique).DistinctBy((CraftMod m) => m.Id).Take(Math.Max(0, unique.RandomCount))
			select NewMod(rbase, m, "random")).ToList();
	}

	public CrafterCatalog WithExtension(IEnumerable<string> lines)
	{
		Dictionary<string, CraftMod> dictionary = new Dictionary<string, CraftMod>(Mods, StringComparer.Ordinal);
		Dictionary<string, List<string>> dictionary2 = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		Dictionary<string, string> dictionary3 = new Dictionary<string, string>(StringComparer.Ordinal);
		List<CraftUnique> list = new List<CraftUnique>();
		Dictionary<string, List<string>> dictionary4 = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		Dictionary<string, List<CraftAnoint>> dictionary5 = new Dictionary<string, List<CraftAnoint>>(StringComparer.Ordinal);
		List<CraftGem> list2 = new List<CraftGem>(Gems);
		List<CraftGive> list3 = new List<CraftGive>(Gives);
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
			case 3:
				switch (text[0])
				{
				case 'm':
				{
					if (!(text == "mod") || !rootElement.TryGetProperty("families", out var value20) || !rootElement.TryGetProperty("stats", out var value21))
					{
						break;
					}
					string id3 = Str(rootElement, "id");
					string name4 = Str(rootElement, "name");
					int generation = Int(rootElement, "generation");
					int domain = Int(rootElement, "domain");
					int level2 = Int(rootElement, "level");
					List<int> list14 = new List<int>();
					list14.AddRange(from f in value20.EnumerateArray()
						select f.GetInt32());
					List<int> families = new List<int>(list14);
					List<string> list15 = new List<string>();
					IEnumerable<string?> collection;
					if (!rootElement.TryGetProperty("tags", out var value22))
					{
						IEnumerable<string> enumerable = Array.Empty<string>();
						collection = enumerable;
					}
					else
					{
						collection = from t in value22.EnumerateArray()
							select t.GetString();
					}
					list15.AddRange(collection);
					List<string> tags = new List<string>(list15);
					List<CraftStat> list16 = new List<CraftStat>();
					list16.AddRange(from s in value21.EnumerateArray()
						select new CraftStat(Str(s, "id"), Int(s, "min"), Int(s, "max")));
					List<CraftStat> stats = new List<CraftStat>(list16);
					object wTreeTiers;
					if (!rootElement.TryGetProperty("wt", out var value23))
					{
						wTreeTiers = null;
					}
					else
					{
						List<int> list17 = new List<int>();
						list17.AddRange(from t in value23.EnumerateArray()
							select t.GetInt32());
						IReadOnlyList<int> readOnlyList2 = new List<int>(list17);
						wTreeTiers = readOnlyList2;
					}
					CraftMod craftMod = new CraftMod(id3, name4, generation, domain, level2, families, tags, stats, (IReadOnlyList<int>?)wTreeTiers);
					int num;
					if (dictionary.TryGetValue(craftMod.Id, out var value24))
					{
						IReadOnlyList<int> readOnlyList2 = value24.WTreeTiers;
						num = ((readOnlyList2 != null && readOnlyList2.Count > 0) ? 1 : 0);
					}
					else
					{
						num = 0;
					}
					bool flag = (byte)num != 0;
					IReadOnlyList<int> wTreeTiers2 = craftMod.WTreeTiers;
					if (wTreeTiers2 != null && wTreeTiers2.Count > 0)
					{
						dictionary[craftMod.Id] = (((object)value24 == null) ? craftMod : value24 with
						{
							WTreeTiers = wTreeTiers2
						});
					}
					else
					{
						dictionary.TryAdd(craftMod.Id, flag ? craftMod with
						{
							WTreeTiers = value24.WTreeTiers
						} : craftMod);
					}
					break;
				}
				case 'g':
				{
					if (!(text == "gem"))
					{
						break;
					}
					string id2 = Str(rootElement, "id");
					string name3 = Str(rootElement, "name");
					string text4 = Str(rootElement, "class");
					bool support = Bool(rootElement, "support");
					int colour = Int(rootElement, "colour");
					bool awakened = Bool(rootElement, "awakened");
					bool exceptional = Bool(rootElement, "exceptional");
					int maxLevel = Int(rootElement, "maxLevel");
					IReadOnlyList<string> variants;
					if (!rootElement.TryGetProperty("variants", out var value17) || value17.ValueKind != JsonValueKind.Array)
					{
						IReadOnlyList<string> readOnlyList = Array.Empty<string>();
						variants = readOnlyList;
					}
					else
					{
						List<string> list13 = new List<string>();
						list13.AddRange(from v in value17.EnumerateArray()
							select v.GetString());
						IReadOnlyList<string> readOnlyList = new List<string>(list13);
						variants = readOnlyList;
					}
					CraftGem gem = new CraftGem(id2, name3, text4, support, colour, awakened, exceptional, maxLevel, variants)
					{
						Zh = ((rootElement.TryGetProperty("zh", out var value18) && value18.ValueKind == JsonValueKind.String) ? value18.GetString() : null),
						SupportIndex = ((rootElement.TryGetProperty("supportIndex", out var value19) && value19.ValueKind == JsonValueKind.Number) ? value19.GetInt32() : 0)
					};
					if (gem.SupportIndex == 0)
					{
						CraftGem craftGem = Gems.FirstOrDefault((CraftGem g) => g.Id == gem.Id);
						if ((object)craftGem != null)
						{
							gem = gem with
							{
								SupportIndex = craftGem.SupportIndex
							};
						}
					}
					list2.RemoveAll((CraftGem g) => g.Id == gem.Id);
					list2.Add(gem);
					break;
				}
				}
				break;
			case 6:
				switch (text[0])
				{
				case 'p':
					if (text == "ptitle")
					{
						dictionary3[Str(rootElement, "pool")] = Str(rootElement, "title");
					}
					break;
				case 'u':
				{
					if (!(text == "unique"))
					{
						break;
					}
					List<(string, string, IReadOnlyList<string>)> list7 = new List<(string, string, IReadOnlyList<string>)>();
					if (rootElement.TryGetProperty("variants", out var value9))
					{
						foreach (JsonElement item4 in value9.EnumerateArray())
						{
							string item2 = Str(item4, "name");
							string? item3 = (item4.TryGetProperty("base", out var value10) ? value10.GetString() : null);
							List<string> list8 = new List<string>();
							list8.AddRange(from m in item4.GetProperty("mods").EnumerateArray()
								select m.GetString());
							list7.Add((item2, item3, new List<string>(list8)));
						}
					}
					JsonElement jsonElement = ((rootElement.TryGetProperty("random", out var value11) && value11.ValueKind == JsonValueKind.Object) ? value11 : default(JsonElement));
					string name2 = Str(rootElement, "name");
					string text3 = Str(rootElement, "base");
					int level = Int(rootElement, "level");
					bool corrupted = Bool(rootElement, "corrupted");
					bool mirrored = Bool(rootElement, "mirrored");
					int influences = Int(rootElement, "influences");
					int fractured = Int(rootElement, "fractured");
					bool encounterOnly = Bool(rootElement, "encounterOnly");
					List<string> list9 = new List<string>();
					list9.AddRange(from m in rootElement.GetProperty("mods").EnumerateArray()
						select m.GetString());
					List<string> mods = new List<string>(list9);
					List<string> list10 = new List<string>();
					list10.AddRange(from m in rootElement.GetProperty("implicits").EnumerateArray()
						select m.GetString());
					CraftUnique obj = new CraftUnique(name2, text3, level, corrupted, mirrored, influences, fractured, encounterOnly, mods, new List<string>(list10), list7)
					{
						Zh = (rootElement.TryGetProperty("zh", out var value12) ? value12.GetString() : null),
						RandomCount = ((jsonElement.ValueKind == JsonValueKind.Object && jsonElement.TryGetProperty("count", out var value13)) ? value13.GetInt32() : 0),
						RandomPool = ((jsonElement.ValueKind == JsonValueKind.Object && jsonElement.TryGetProperty("pool", out var value14)) ? value14.GetString() : null)
					};
					IReadOnlyList<string> randomMods;
					if (jsonElement.ValueKind != JsonValueKind.Object || !jsonElement.TryGetProperty("mods", out var value15))
					{
						IReadOnlyList<string> readOnlyList = Array.Empty<string>();
						randomMods = readOnlyList;
					}
					else
					{
						List<string> list11 = new List<string>();
						list11.AddRange(from m in value15.EnumerateArray()
							select m.GetString());
						IReadOnlyList<string> readOnlyList = new List<string>(list11);
						randomMods = readOnlyList;
					}
					obj.RandomMods = randomMods;
					list.Add(obj);
					break;
				}
				case 'a':
				{
					if (text == "anoint" && rootElement.TryGetProperty("oils", out var value2) && rootElement.TryGetProperty("class", out var value3))
					{
						List<string> list5 = new List<string>();
						list5.AddRange(from o in value2.EnumerateArray()
							select o.GetString());
						CraftAnoint item = new CraftAnoint(new List<string>(list5), rootElement.TryGetProperty("name", out var value4) ? (value4.GetString() ?? "") : "", rootElement.TryGetProperty("en", out var value5) ? (value5.GetString() ?? "") : "", rootElement.TryGetProperty("graphId", out var value6) ? value6.GetInt32() : 0, rootElement.TryGetProperty("mod", out var value7) ? value7.GetString() : null);
						if (!dictionary5.TryGetValue(value3.GetString() ?? "", out var value8))
						{
							value8 = (dictionary5[value3.GetString() ?? ""] = new List<CraftAnoint>());
						}
						value8.Add(item);
					}
					break;
				}
				}
				break;
			case 5:
				switch (text[0])
				{
				case 'm':
					if (text == "mpool")
					{
						if (!dictionary2.TryGetValue(Str(rootElement, "pool") + "|" + Str(rootElement, "class"), out var value16))
						{
							value16 = (dictionary2[Str(rootElement, "pool") + "|" + Str(rootElement, "class")] = new List<string>());
						}
						value16.Add(Str(rootElement, "id"));
					}
					break;
				case 'u':
					if (text == "upool")
					{
						dictionary4[Str(rootElement, "id")] = (from m in rootElement.GetProperty("mods").EnumerateArray()
							select m.GetString()).ToList();
					}
					break;
				}
				break;
			case 4:
				if (text == "give")
				{
					string id = Str(rootElement, "id");
					string name = Str(rootElement, "name");
					string text2 = Str(rootElement, "class");
					int maxStack = Int(rootElement, "maxStack");
					int dropLevel = Int(rootElement, "dropLevel");
					List<int> list4 = new List<int>();
					list4.AddRange(from r in rootElement.GetProperty("requirements").EnumerateArray()
						select r.GetInt32());
					CraftGive give = new CraftGive(id, name, text2, maxStack, dropLevel, new List<int>(list4))
					{
						Zh = ((rootElement.TryGetProperty("zh", out var value) && value.ValueKind == JsonValueKind.String) ? value.GetString() : null)
					};
					list3.RemoveAll((CraftGive g) => g.Id == give.Id);
					list3.Add(give);
				}
				break;
			}
		}
		Dictionary<string, CraftPoolInfo> dictionary6 = new Dictionary<string, CraftPoolInfo>(StringComparer.Ordinal);
		foreach (IGrouping<string, KeyValuePair<string, List<string>>> item5 in from p in dictionary2
			group p by p.Key.Split('|')[0])
		{
			Dictionary<string, IReadOnlyList<string>> byClass = item5.ToDictionary<KeyValuePair<string, List<string>>, string, IReadOnlyList<string>>((KeyValuePair<string, List<string>> g) => g.Key.Split('|')[1], (KeyValuePair<string, List<string>> g) => new List<string>(g.Value.ToArray()), StringComparer.Ordinal);
			dictionary6[item5.Key] = new CraftPoolInfo(item5.Key, dictionary3.GetValueOrDefault(item5.Key, item5.Key), byClass);
		}
		return new CrafterCatalog(new Dictionary<string, string>(Classes, StringComparer.Ordinal), Bases.ToList(), dictionary, new Dictionary<int, IReadOnlyList<CraftMod>>(Pools), _descriptions, Words.ToList(), dictionary6, list, dictionary5.ToDictionary<KeyValuePair<string, List<CraftAnoint>>, string, IReadOnlyList<CraftAnoint>>((KeyValuePair<string, List<CraftAnoint>> g) => g.Key, (KeyValuePair<string, List<CraftAnoint>> g) => new List<CraftAnoint>(g.Value.ToArray()), StringComparer.Ordinal), dictionary4.ToDictionary<KeyValuePair<string, List<string>>, string, IReadOnlyList<string>>((KeyValuePair<string, List<string>> p) => p.Key, (KeyValuePair<string, List<string>> p) => new List<string>(p.Value.ToArray()), StringComparer.Ordinal))
		{
			Gems = new List<CraftGem>(list2.ToArray()),
			Gives = new List<CraftGive>(list3.ToArray())
		};
	}

	private static bool Bool(JsonElement e, string name)
	{
		if (e.TryGetProperty(name, out var value))
		{
			return value.GetBoolean();
		}
		return false;
	}

	private CrafterCatalog(Dictionary<string, string> classes, List<CraftBase> bases, Dictionary<string, CraftMod> mods, Dictionary<int, IReadOnlyList<CraftMod>> pools, Dictionary<string, StatDescription> descriptions, List<RareWord> words, Dictionary<string, CraftPoolInfo>? modPools = null, List<CraftUnique>? uniques = null, Dictionary<string, IReadOnlyList<CraftAnoint>>? anoints = null, Dictionary<string, IReadOnlyList<string>>? uniquePools = null)
	{
		Classes = classes;
		Bases = bases;
		Mods = mods;
		Pools = pools;
		_descriptions = descriptions;
		Words = words;
		ModPools = modPools ?? new Dictionary<string, CraftPoolInfo>();
		Uniques = uniques ?? new List<CraftUnique>();
		Anoints = anoints ?? new Dictionary<string, IReadOnlyList<CraftAnoint>>();
		UniquePools = uniquePools ?? new Dictionary<string, IReadOnlyList<string>>();
	}

	public static async Task<CrafterCatalog> LoadAsync()
	{
		string text = Repo.ServerDll("Gateway");
		if (!File.Exists(text))
		{
			throw new FileNotFoundException(L.Text("{0} is not built yet: start the servers once (live.ps1 builds it)", new object[1] { text }));
		}
		DateTime built = File.GetLastWriteTimeUtc(text);
		CrafterCatalog loaded = _loaded;
		if (loaded != null && loaded.Built == built)
		{
			return loaded;
		}
		if (!HasCrafter(GatewayAssembly(text)))
		{
			throw new InvalidOperationException(NoCrafter);
		}
		CrafterCatalog crafterCatalog = Parse(await CommandCatalog.AskGateway(TimeSpan.FromSeconds(90L), text, "crafter")).WithExtension(ExtensionLines());
		if (crafterCatalog.Bases.Count == 0)
		{
			throw new InvalidOperationException(NoCrafter);
		}
		crafterCatalog.Built = built;
		_loaded = crafterCatalog;
		return crafterCatalog;
	}

	private static IEnumerable<string> ExtensionLines()
	{
		string path = PortableTablePath("crafter-ext.jsonl");
		try
		{
			if (File.Exists(path))
			{
				return File.ReadLines(path);
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
		path = Path.Combine(SettingsStore.DataDirectory, "localization", "crafter-ext.jsonl");
		try
		{
			if (File.Exists(path))
			{
				return File.ReadLines(path);
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return Array.Empty<string>();
		}
		return EmbeddedResourceLines("crafter-ext-full.jsonl");
	}

	internal static IEnumerable<string> LanguageFileLines(string language)
	{
		string path = PortableTablePath("crafter." + language + ".jsonl");
		try
		{
			if (File.Exists(path))
			{
				return File.ReadLines(path);
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
		path = Path.Combine(SettingsStore.DataDirectory, "localization", "crafter." + language + ".jsonl");
		try
		{
			if (File.Exists(path))
			{
				return File.ReadLines(path);
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
		if (!(language == "zh-CN"))
		{
			return Array.Empty<string>();
		}
		return EmbeddedResourceLines("crafter-full.jsonl");
	}

	internal static string PortableTablePath(string fileName)
	{
		return Path.Combine(AppContext.BaseDirectory, "localization", fileName);
	}

	internal static IEnumerable<string> EmbeddedResourceLines(string logicalName)
	{
		Assembly[] array = new Assembly[2]
		{
			Assembly.GetEntryAssembly(),
			typeof(CrafterCatalog).Assembly
		};
		foreach (Assembly assembly in array)
		{
			if ((object)assembly == null)
			{
				continue;
			}
			try
			{
				string text = assembly.GetManifestResourceNames().FirstOrDefault(delegate(string n)
				{
					string text3 = n.Replace('/', '.');
					return text3 == logicalName || text3.EndsWith("." + logicalName, StringComparison.Ordinal);
				});
				if (text == null)
				{
					continue;
				}
				using Stream stream = assembly.GetManifestResourceStream(text);
				if (stream == null)
				{
					continue;
				}
				using StreamReader streamReader = new StreamReader(stream);
				List<string> list = new List<string>();
				while (true)
				{
					string text2 = streamReader.ReadLine();
					if (text2 == null)
					{
						break;
					}
					list.Add(text2);
				}
				return list;
			}
			catch (Exception ex) when (((ex is IOException || ex is ArgumentException) ? 1 : 0) != 0)
			{
			}
		}
		return Array.Empty<string>();
	}

	internal static void ReleasePortableTables()
	{
		(string, string)[] array = new(string, string)[2]
		{
			("crafter-ext.jsonl", "crafter-ext-full.jsonl"),
			("crafter.zh-CN.jsonl", "crafter-full.jsonl")
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, string) tuple = array[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			string text = PortableTablePath(item);
			if (File.Exists(text) && new FileInfo(text).Length > 0)
			{
				continue;
			}
			List<string> list = EmbeddedResourceLines(item2).ToList();
			if (list.Count != 0)
			{
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(text));
					File.WriteAllLines(text, list);
				}
				catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
				{
				}
			}
		}
	}

	internal static string GatewayAssembly(string gateway)
	{
		if (!gateway.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
		{
			if (!gateway.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				return gateway + ".dll";
			}
			return gateway.Substring(0, gateway.Length - 4) + ".dll";
		}
		return gateway;
	}

	internal static bool HasCrafter(string assembly)
	{
		try
		{
			using FileStream peStream = File.OpenRead(assembly);
			using PEReader pEReader = new PEReader((Stream)peStream);
			if (!pEReader.HasMetadata)
			{
				return false;
			}
			MetadataReader metadata = pEReader.GetMetadataReader();
			return metadata.TypeDefinitions.Any((TypeDefinitionHandle t) => metadata.StringComparer.Equals(metadata.GetTypeDefinition(t).Name, "ItemCrafter"));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is BadImageFormatException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private static bool Complete(JsonElement e, string? kind)
	{
		JsonElement value;
		switch (kind)
		{
		case "mod":
			return e.TryGetProperty("id", out value) && e.TryGetProperty("name", out value) && e.TryGetProperty("generation", out value) && e.TryGetProperty("domain", out value) && e.TryGetProperty("level", out value) && e.TryGetProperty("stats", out value) && e.TryGetProperty("families", out value) && e.TryGetProperty("tags", out value);
		case "base":
			return e.TryGetProperty("id", out value) && e.TryGetProperty("name", out value) && e.TryGetProperty("class", out value) && e.TryGetProperty("width", out value) && e.TryGetProperty("height", out value) && e.TryGetProperty("dropLevel", out value) && e.TryGetProperty("requirements", out value) && e.TryGetProperty("quality", out value) && e.TryGetProperty("implicits", out value);
		case "modname":
		case "class":
			return e.TryGetProperty("id", out value) && e.TryGetProperty("name", out value);
		case "pool":
			return e.TryGetProperty("id", out value) && e.TryGetProperty("mods", out value);
		default:
			return true;
		}
	}

	internal static CrafterCatalog Parse(string jsonLines)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
		List<CraftBase> list = new List<CraftBase>();
		Dictionary<string, CraftMod> mods = new Dictionary<string, CraftMod>(StringComparer.Ordinal);
		Dictionary<int, List<string>> dictionary2 = new Dictionary<int, List<string>>();
		Dictionary<string, StatDescription> dictionary3 = new Dictionary<string, StatDescription>(StringComparer.Ordinal);
		List<RareWord> list2 = new List<RareWord>();
		List<CraftGem> list3 = new List<CraftGem>();
		List<CraftGive> list4 = new List<CraftGive>();
		string[] array = jsonLines.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text in array)
		{
			if (!text.StartsWith('{'))
			{
				continue;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument.RootElement;
			string kind = (rootElement.TryGetProperty("type", out var value) ? value.GetString() : null);
			if (!Complete(rootElement, kind))
			{
				continue;
			}
			string text2 = rootElement.GetProperty("type").GetString();
			if (text2 == null)
			{
				continue;
			}
			switch (text2.Length)
			{
			case 4:
				switch (text2[0])
				{
				case 'p':
					if (text2 == "pool")
					{
						dictionary2[rootElement.GetProperty("id").GetInt32()] = (from m in rootElement.GetProperty("mods").EnumerateArray()
							select m.GetString()).ToList();
					}
					break;
				case 'b':
				{
					if (!(text2 == "base"))
					{
						break;
					}
					Dictionary<string, int> dictionary4 = new Dictionary<string, int>(StringComparer.Ordinal);
					string[] array2 = new string[4] { "pool", "crafted", "corrupted", "eldritch" };
					foreach (string text4 in array2)
					{
						if (rootElement.TryGetProperty(text4, out var value3))
						{
							dictionary4[text4] = value3.GetInt32();
						}
					}
					if (rootElement.TryGetProperty("influence", out var value4))
					{
						foreach (JsonProperty item in value4.EnumerateObject())
						{
							dictionary4[item.Name] = item.Value.GetInt32();
						}
					}
					string id2 = Str(rootElement, "id");
					string name2 = Str(rootElement, "name");
					string text5 = Str(rootElement, "class");
					int width = Int(rootElement, "width");
					int height = Int(rootElement, "height");
					int dropLevel2 = Int(rootElement, "dropLevel");
					List<int> list6 = new List<int>();
					list6.AddRange(from r in rootElement.GetProperty("requirements").EnumerateArray()
						select r.GetInt32());
					List<int> requirements = new List<int>(list6);
					int sockets = Int(rootElement, "sockets");
					bool boolean = rootElement.GetProperty("quality").GetBoolean();
					List<string> list7 = new List<string>();
					list7.AddRange(from m in rootElement.GetProperty("implicits").EnumerateArray()
						select m.GetString());
					List<string> implicits = new List<string>(list7);
					IReadOnlyList<CraftEnchant> enchants;
					if (!rootElement.TryGetProperty("enchants", out var value5))
					{
						IReadOnlyList<CraftEnchant> readOnlyList = Array.Empty<CraftEnchant>();
						enchants = readOnlyList;
					}
					else
					{
						List<CraftEnchant> list8 = new List<CraftEnchant>();
						list8.AddRange(value5.EnumerateArray().Select(Enchant));
						IReadOnlyList<CraftEnchant> readOnlyList = new List<CraftEnchant>(list8);
						enchants = readOnlyList;
					}
					list.Add(new CraftBase(id2, name2, text5, width, height, dropLevel2, requirements, sockets, boolean, implicits, dictionary4, enchants, rootElement.TryGetProperty("cluster", out var value6) ? Cluster(value6) : null));
					break;
				}
				case 'd':
				{
					if (!(text2 == "desc"))
					{
						break;
					}
					StatDescription statDescription = ParseDescription(rootElement);
					foreach (string stat in statDescription.Stats)
					{
						dictionary3.TryAdd(stat, statDescription);
					}
					break;
				}
				case 'w':
					if (text2 == "word")
					{
						list2.Add(new RareWord(Int(rootElement, "list"), rootElement.GetProperty("key").GetUInt32(), Str(rootElement, "text")));
					}
					break;
				case 'g':
					if (text2 == "give")
					{
						string id = Str(rootElement, "id");
						string name = Str(rootElement, "name");
						string text3 = Str(rootElement, "class");
						int maxStack = Int(rootElement, "maxStack");
						int dropLevel = Int(rootElement, "dropLevel");
						List<int> list5 = new List<int>();
						list5.AddRange(from r in rootElement.GetProperty("requirements").EnumerateArray()
							select r.GetInt32());
						list4.Add(new CraftGive(id, name, text3, maxStack, dropLevel, new List<int>(list5))
						{
							Zh = ((rootElement.TryGetProperty("zh", out var value2) && value2.ValueKind == JsonValueKind.String) ? value2.GetString() : null)
						});
					}
					break;
				}
				break;
			case 3:
				switch (text2[0])
				{
				case 'm':
					if (text2 == "mod")
					{
						string id4 = Str(rootElement, "id");
						string name4 = Str(rootElement, "name");
						int generation = Int(rootElement, "generation");
						int domain = Int(rootElement, "domain");
						int level = Int(rootElement, "level");
						List<int> list10 = new List<int>();
						list10.AddRange(from f in rootElement.GetProperty("families").EnumerateArray()
							select f.GetInt32());
						List<int> families = new List<int>(list10);
						List<string> list11 = new List<string>();
						list11.AddRange(from t in rootElement.GetProperty("tags").EnumerateArray()
							select t.GetString());
						List<string> tags = new List<string>(list11);
						List<CraftStat> list12 = new List<CraftStat>();
						list12.AddRange(from s in rootElement.GetProperty("stats").EnumerateArray()
							select new CraftStat(Str(s, "id"), Int(s, "min"), Int(s, "max")));
						CraftMod craftMod = new CraftMod(id4, name4, generation, domain, level, families, tags, new List<CraftStat>(list12));
						mods[craftMod.Id] = craftMod;
					}
					break;
				case 'g':
				{
					if (!(text2 == "gem"))
					{
						break;
					}
					string id3 = Str(rootElement, "id");
					string name3 = Str(rootElement, "name");
					string text6 = Str(rootElement, "class");
					bool support = Bool(rootElement, "support");
					int colour = Int(rootElement, "colour");
					bool awakened = Bool(rootElement, "awakened");
					bool exceptional = Bool(rootElement, "exceptional");
					int maxLevel = Int(rootElement, "maxLevel");
					IReadOnlyList<string> variants;
					if (!rootElement.TryGetProperty("variants", out var value7) || value7.ValueKind != JsonValueKind.Array)
					{
						IReadOnlyList<string> readOnlyList2 = Array.Empty<string>();
						variants = readOnlyList2;
					}
					else
					{
						List<string> list9 = new List<string>();
						list9.AddRange(from v in value7.EnumerateArray()
							select v.GetString());
						IReadOnlyList<string> readOnlyList2 = new List<string>(list9);
						variants = readOnlyList2;
					}
					list3.Add(new CraftGem(id3, name3, text6, support, colour, awakened, exceptional, maxLevel, variants)
					{
						Zh = ((rootElement.TryGetProperty("zh", out var value8) && value8.ValueKind == JsonValueKind.String) ? value8.GetString() : null),
						SupportIndex = ((rootElement.TryGetProperty("supportIndex", out var value9) && value9.ValueKind == JsonValueKind.Number) ? value9.GetInt32() : 0)
					});
					break;
				}
				}
				break;
			case 5:
				if (text2 == "class")
				{
					dictionary[Str(rootElement, "id")] = Str(rootElement, "name");
				}
				break;
			}
		}
		Dictionary<int, IReadOnlyList<CraftMod>> pools = ((IEnumerable<KeyValuePair<int, List<string>>>)dictionary2).ToDictionary((Func<KeyValuePair<int, List<string>>, int>)((KeyValuePair<int, List<string>> p) => p.Key), (Func<KeyValuePair<int, List<string>>, IReadOnlyList<CraftMod>>)delegate(KeyValuePair<int, List<string>> p)
		{
			List<CraftMod> list13 = new List<CraftMod>();
			list13.AddRange(p.Value.Select(((IReadOnlyDictionary<string, CraftMod>)mods).GetValueOrDefault<string, CraftMod>).OfType<CraftMod>());
			return new List<CraftMod>(list13);
		});
		return new CrafterCatalog(dictionary, list, mods, pools, dictionary3, list2)
		{
			Gems = list3,
			Gives = list4
		};
	}

	internal static StatDescription ParseDescription(JsonElement e)
	{
		List<string> list = new List<string>();
		list.AddRange(from s in e.GetProperty("stats").EnumerateArray()
			select s.GetString());
		List<string> stats = new List<string>(list);
		List<DescriptionVariant> list2 = new List<DescriptionVariant>();
		list2.AddRange(e.GetProperty("variants").EnumerateArray().Select(delegate(JsonElement v)
		{
			List<string> list3 = new List<string>();
			list3.AddRange(from w in v.GetProperty("when").EnumerateArray()
				select w.GetString());
			List<string> when = new List<string>(list3);
			string text = Str(v, "text");
			List<(string, int)> list4 = new List<(string, int)>();
			list4.AddRange(from h in v.GetProperty("handlers").EnumerateArray()
				select (h[0].GetString(), h[1].GetInt32()));
			return new DescriptionVariant(when, text, new List<(string, int)>(list4));
		}));
		return new StatDescription(stats, new List<DescriptionVariant>(list2));
	}

	private static CraftEnchant Enchant(JsonElement e)
	{
		string id = Str(e, "id");
		List<int> list = new List<int>();
		list.AddRange(from v in e.GetProperty("values").EnumerateArray()
			select v.GetInt32());
		List<int> values = new List<int>(list);
		IReadOnlyList<(int, int)> ranges;
		if (!e.TryGetProperty("ranges", out var value))
		{
			IReadOnlyList<(int, int)> readOnlyList = Array.Empty<(int, int)>();
			ranges = readOnlyList;
		}
		else
		{
			List<(int, int)> list2 = new List<(int, int)>();
			list2.AddRange(from r in value.EnumerateArray()
				select (r[0].GetInt32(), r[1].GetInt32()));
			IReadOnlyList<(int, int)> readOnlyList = new List<(int, int)>(list2);
			ranges = readOnlyList;
		}
		return new CraftEnchant(id, values, ranges);
	}

	private static CraftCluster Cluster(JsonElement e)
	{
		JsonElement property = e.GetProperty("passives");
		int size = Int(e, "size");
		string passives = Str(property, "mod");
		int min = Int(property, "min");
		int max = Int(property, "max");
		List<(int, string)> list = new List<(int, string)>();
		list.AddRange(from s in e.GetProperty("sockets").EnumerateArray()
			select (Int(s, "count"), Str(s, "mod")));
		List<(int, string)> sockets = new List<(int, string)>(list);
		List<CraftTheme> list2 = new List<CraftTheme>();
		list2.AddRange(e.GetProperty("themes").EnumerateArray().Select(delegate(JsonElement t)
		{
			int value = Int(t, "value");
			string name = Str(t, "name");
			string tag = Str(t, "tag");
			List<CraftStat> list3 = new List<CraftStat>();
			list3.AddRange(from s in t.GetProperty("stats").EnumerateArray()
				select new CraftStat(Str(s, "id"), Int(s, "value"), Int(s, "value")));
			return new CraftTheme(value, name, tag, new List<CraftStat>(list3), Int(t, "pool"));
		}));
		return new CraftCluster(size, passives, min, max, sockets, new List<CraftTheme>(list2));
	}

	private static string Str(JsonElement e, string name)
	{
		return e.GetProperty(name).GetString() ?? "";
	}

	private static int Int(JsonElement e, string name)
	{
		return e.GetProperty(name).GetInt32();
	}

	public IReadOnlyList<CraftMod> Pool(CraftBase b, string key, IEnumerable<CraftedMod>? mods = null)
	{
		if (!Pools.TryGetValue(PoolId(b, key, mods), out IReadOnlyList<CraftMod> value))
		{
			return Array.Empty<CraftMod>();
		}
		return value;
	}

	public int PoolId(CraftBase b, string key, IEnumerable<CraftedMod>? mods = null)
	{
		if (key == "pool" && mods != null)
		{
			CraftTheme craftTheme = Theme(b, mods);
			if ((object)craftTheme != null)
			{
				return craftTheme.Pool;
			}
		}
		return b.Pools.GetValueOrDefault(key, -1);
	}

	public int ThemeIndex(CraftBase b)
	{
		CraftCluster cluster = b.Cluster;
		if ((object)cluster != null)
		{
			CraftMod valueOrDefault = Mods.GetValueOrDefault(cluster.Passives);
			if ((object)valueOrDefault != null)
			{
				return valueOrDefault.Stats.ToList().FindIndex((CraftStat s) => s.Id == "local_jewel_expansion_passive_node_index");
			}
		}
		return -1;
	}

	public CraftTheme? Theme(CraftBase b, IEnumerable<CraftedMod> mods)
	{
		int at = ThemeIndex(b);
		if (at >= 0)
		{
			CraftedMod passives = mods.FirstOrDefault((CraftedMod m) => m.Id == b.Cluster.Passives);
			if (passives != null && at < passives.Values.Count)
			{
				return b.Cluster.Themes.FirstOrDefault((CraftTheme t) => t.Value == passives.Values[at]);
			}
		}
		return null;
	}

	public IReadOnlyList<string> ThemeLines(CraftTheme theme)
	{
		List<string> list = new List<string>();
		list.AddRange(from l in ThemeStats(theme, Description)
			select "Added Small Passive Skills grant: " + l);
		return new List<string>(list);
	}

	internal static IReadOnlyList<string> ThemeStats(CraftTheme theme, Func<string, StatDescription?> describe)
	{
		return ModText.Lines(new CraftMod("", "", 0, 0, 0, Array.Empty<int>(), Array.Empty<string>(), theme.Stats), describe, null);
	}

	public IReadOnlyList<string> Lines(CraftBase? b, CraftedMod m, CraftMod mod)
	{
		if (b?.Cluster?.Passives == mod.Id)
		{
			CraftTheme craftTheme = Theme(b, new List<CraftedMod> { m });
			if ((object)craftTheme != null)
			{
				IReadOnlyList<string> readOnlyList = Lines(mod, m.Values);
				IReadOnlyList<string> readOnlyList2 = ThemeLines(craftTheme);
				int num = 0;
				string[] array = new string[readOnlyList.Count + readOnlyList2.Count];
				foreach (string item in readOnlyList)
				{
					array[num] = item;
					num++;
				}
				foreach (string item2 in readOnlyList2)
				{
					array[num] = item2;
					num++;
				}
				return new List<string>(array);
			}
		}
		return Lines(mod, m.Values);
	}

	public StatDescription? Description(string stat)
	{
		return _descriptions.GetValueOrDefault(stat);
	}

	public List<CraftedMod> NewMods(CraftBase b)
	{
		List<CraftedMod> list = new List<CraftedMod>();
		list.AddRange(from e in b.Enchants
			where Mods.ContainsKey(e.Id)
			select new CraftedMod
			{
				Id = e.Id,
				Section = "enchant",
				Values = e.Values.ToList()
			});
		list.AddRange(from m in b.Implicits.Select(Mods.GetValueOrDefault<string, CraftMod>).OfType<CraftMod>()
			select NewMod(b, m, "implicit"));
		return list;
	}

	public static CraftedMod NewMod(CraftBase? b, CraftMod mod, string section)
	{
		if (section == "enchant")
		{
			CraftEnchant craftEnchant = b?.Enchants.FirstOrDefault((CraftEnchant e) => e.Id == mod.Id);
			if ((object)craftEnchant != null)
			{
				return new CraftedMod
				{
					Id = mod.Id,
					Section = section,
					Values = craftEnchant.Values.ToList()
				};
			}
		}
		return new CraftedMod
		{
			Id = mod.Id,
			Section = section,
			Values = mod.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToList()
		};
	}

	public static (int Min, int Max) Range(CraftBase? b, CraftedMod m, CraftMod mod, int index)
	{
		if (m.Section == "enchant")
		{
			CraftEnchant craftEnchant = b?.Enchants.FirstOrDefault((CraftEnchant e) => e.Id == m.Id);
			if ((object)craftEnchant != null && index < craftEnchant.Ranges.Count)
			{
				return craftEnchant.Ranges[index];
			}
		}
		CraftStat craftStat = mod.Stats[index];
		return (Min: Math.Min(craftStat.Min, craftStat.Max), Max: Math.Max(craftStat.Min, craftStat.Max));
	}

	public int Tier(int pool, CraftMod mod)
	{
		lock (_tiers)
		{
			if (!_tiers.TryGetValue(pool, out Dictionary<string, int> value))
			{
				value = new Dictionary<string, int>(StringComparer.Ordinal);
				foreach (IGrouping<string, CraftMod> item in from m in Pools.GetValueOrDefault(pool, Array.Empty<CraftMod>())
					group m by m.Group)
				{
					int num = 1;
					foreach (CraftMod item2 in item.OrderByDescending((CraftMod m) => m.Level))
					{
						value[item2.Id] = num++;
					}
				}
				_tiers[pool] = value;
			}
			return value.GetValueOrDefault(mod.Id, 1);
		}
	}

	public IReadOnlyList<CraftMod> Tiers(int pool, CraftMod mod)
	{
		List<CraftMod> list = new List<CraftMod>();
		list.AddRange(from m in Pools.GetValueOrDefault(pool, Array.Empty<CraftMod>())
			where m.Group == mod.Group
			orderby m.Level descending
			select m);
		return new List<CraftMod>(list);
	}

	public IReadOnlyList<string> Lines(CraftMod mod, IReadOnlyList<int>? values = null)
	{
		return ModText.Lines(mod, Description, values);
	}
}
