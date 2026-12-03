#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Waypoint;

internal sealed class CraftedItem
{
	private static readonly JsonSerializerOptions SpecJson = new JsonSerializerOptions(JsonSerializerDefaults.Web)
	{
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	public string Key { get; set; } = Guid.NewGuid().ToString("N");

	public string Label { get; set; } = "";

	public string Base { get; set; } = "";

	public string Rarity { get; set; } = "rare";

	public string? Unique { get; set; }

	public string? Variant { get; set; }

	public bool Relic { get; set; }

	public int ItemLevel { get; set; } = 84;

	public int Quality { get; set; }

	public bool Identified { get; set; } = true;

	public List<string> States { get; set; } = new List<string>();

	public List<uint>? Name { get; set; }

	public int? GemLevel { get; set; }

	public int? GemVariant { get; set; }

	public int? GemSupport { get; set; }

	public int Amount { get; set; } = 1;

	public string? Sockets { get; set; }

	public List<CraftedCrucibleNode> Crucible { get; set; } = new List<CraftedCrucibleNode>();

	public List<CraftedMod> Mods { get; set; } = new List<CraftedMod>();

	public DateTime Saved { get; set; }

	public CraftedItem Copy()
	{
		return JsonSerializer.Deserialize<CraftedItem>(JsonSerializer.Serialize(this, CraftedItems.Json), CraftedItems.Json);
	}

	public string Spec(IReadOnlyList<CrucibleExtraNode>? extraCrucible = null)
	{
		string text = Base;
		string unique = Unique;
		string rarity = ((unique != null && unique.Length > 0) ? "unique" : Rarity);
		string? unique2 = Unique;
		string? variant = Variant;
		int? relic = (Relic ? new int?(1) : ((int?)null));
		int itemLevel = ItemLevel;
		int? quality = ((Quality > 0) ? new int?(Quality) : ((int?)null));
		bool? identified = (Identified ? ((bool?)null) : new bool?(false));
		List<string> list = States.Where((string s) => !(s == "searing") && !(s == "eater")).ToList();
		List<string> states = ((list != null && list.Count > 0) ? list : null);
		object name2;
		if (Rarity == "rare" && Unique == null)
		{
			List<uint> name = Name;
			if (name != null && name.Count == 2)
			{
				name2 = Name;
				goto IL_0102;
			}
		}
		name2 = null;
		goto IL_0102;
		IL_0102:
		string? sockets = Sockets;
		var mods = from m in Mods.Where(delegate(CraftedMod m)
			{
				int? gemSupport = GemSupport;
				if (!gemSupport.HasValue || gemSupport.GetValueOrDefault() <= 0)
				{
					gemSupport = GemLevel;
					if (!gemSupport.HasValue || gemSupport.GetValueOrDefault() <= 0)
					{
						return true;
					}
				}
				return !m.Id.StartsWith("UniqueTreeWeaponTreeSupport", StringComparison.Ordinal);
			})
			select new
			{
				id = m.Id,
				section = ((m.Section == "random") ? "explicit" : m.Section),
				values = m.Values
			};
		int? gemLevel = GemLevel;
		int? gemLevel2 = ((gemLevel.HasValue && gemLevel.GetValueOrDefault() > 0) ? GemLevel : ((int?)null));
		int? gemVariant = GemVariant;
		gemLevel = GemSupport;
		return JsonSerializer.Serialize(new
		{
			@base = text,
			rarity = rarity,
			unique = unique2,
			variant = variant,
			relic = relic,
			itemLevel = itemLevel,
			quality = quality,
			identified = identified,
			states = states,
			name = (List<uint>)name2,
			sockets = sockets,
			mods = mods,
			gemLevel = gemLevel2,
			gemVariant = gemVariant,
			gemSupport = ((gemLevel.HasValue && gemLevel.GetValueOrDefault() > 0) ? GemSupport : ((int?)null)),
			amount = ((Amount >= 1) ? new int?(Amount) : ((int?)null)),
			content = ((Crucible.Count > 0) ? new Dictionary<string, string> { ["crucible.tree"] = CrucibleTreeJson.Encode(ItemLevel, Crucible, extraCrucible) } : null)
		}, SpecJson);
	}
}
