#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Waypoint;

internal static class CraftedItems
{
	internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static string File => Path.Combine(Settings.Home, "crafted-items.json");

	public static List<CraftedItem> Load()
	{
		try
		{
			return System.IO.File.Exists(File) ? (JsonSerializer.Deserialize<List<CraftedItem>>(System.IO.File.ReadAllText(File), Json) ?? new List<CraftedItem>()) : new List<CraftedItem>();
		}
		catch (Exception ex) when (((ex is IOException || ex is JsonException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return new List<CraftedItem>();
		}
	}

	public static void Save(IEnumerable<CraftedItem> items)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(File));
		string text = File + ".tmp";
		System.IO.File.WriteAllText(text, JsonSerializer.Serialize(items.ToList(), Json));
		System.IO.File.Move(text, File, overwrite: true);
	}
}
