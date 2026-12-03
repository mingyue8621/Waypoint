#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Waypoint;

internal static class CrucibleTreeJson
{
	private static readonly int[] FifthColumnBars = new int[102]
	{
		27072, 28908, 30816, 32868, 35028, 37332, 39744, 42264, 45000, 47880,
		50904, 54144, 57528, 61128, 64980, 68940, 73260, 77760, 82548, 87552,
		92952, 98568, 104508, 110808, 117504, 124560, 131976, 139824, 148140, 156888,
		166140, 176004, 186336, 197208, 208728, 220932, 233748, 247320, 261540, 276660,
		292608, 309384, 327096, 345816, 365544, 386352, 408240, 431424, 455796, 481536,
		508716, 537264, 567468, 599256, 632844, 668160, 705456, 744696, 786060, 829692,
		875628, 924048, 975096, 1028844, 1085544, 1145160, 1208016, 1401624, 1478448, 1559160,
		1719108, 1812744, 1911384, 2015280, 2217204, 2337336, 2463948, 2705472, 2851776, 3005568,
		3294252, 3471588, 3658392, 3825936, 4001148, 4184388, 4184388, 4184388, 4184388, 4184388,
		4184388, 4184388, 4184388, 4184388, 4184388, 4184388, 4184388, 4184388, 4184388, 4184388,
		4184388, 4184388
	};

	private static int BitIndex(int col, int row)
	{
		return col * (col + 1) / 2 + row;
	}

	private static int ColumnOf(int bit)
	{
		int num = 4;
		while (num > 0 && bit < num * (num + 1) / 2)
		{
			num--;
		}
		return num;
	}

	public static string Encode(int itemLevel, IReadOnlyList<CraftedCrucibleNode> nodes, IReadOnlyList<CrucibleExtraNode>? extras = null)
	{
		int num = Math.Min(nodes.Count, 5);
		int num2 = Math.Clamp(itemLevel, 1, 100);
		Dictionary<int, (bool Allocated, CraftedCrucibleNode Node)> slots = new Dictionary<int, (bool, CraftedCrucibleNode)>();
		for (int i = 0; i < num; i++)
		{
			slots[BitIndex(i, 0)] = (true, nodes[i]);
		}
		foreach (CrucibleExtraNode item4 in extras ?? Array.Empty<CrucibleExtraNode>())
		{
			int num3 = Math.Clamp(item4.Column, 0, 4);
			int num4 = Math.Clamp(item4.Row, 1, 2);
			if (num3 == 0 || inColumn(num3) >= ((num3 == 4) ? 1 : 4))
			{
				continue;
			}
			bool num5;
			if (num4 != 1)
			{
				num5 = slots.ContainsKey(BitIndex(num3 - 1, 1));
			}
			else
			{
				if (slots.ContainsKey(BitIndex(num3 - 1, 0)))
				{
					goto IL_00fb;
				}
				num5 = slots.ContainsKey(BitIndex(num3 - 1, 1));
			}
			if (!num5)
			{
				continue;
			}
			goto IL_00fb;
			IL_00fb:
			slots.TryAdd(BitIndex(num3, num4), (false, item4.Node));
		}
		ushort num6 = 0;
		ushort num7 = 0;
		ushort num8 = 0;
		ushort num9 = 0;
		foreach (var item5 in from kv in slots
			orderby kv.Key
			select (Key: kv.Key, Value: kv.Value))
		{
			(bool, CraftedCrucibleNode) item = item5.Item2;
			int item2 = item5.Item1;
			bool item3 = item.Item1;
			num6 |= (ushort)(1 << item2);
			if (item3)
			{
				num7 |= (ushort)(1 << item2);
			}
			int num10 = ColumnOf(item2);
			int num11 = item2 - num10 * (num10 + 1) / 2;
			if (num10 != 0)
			{
				bool flag = false;
				bool flag2 = false;
				switch (num11)
				{
				case 0:
					flag2 = slots.ContainsKey(BitIndex(num10 - 1, 0));
					break;
				case 1:
					flag = slots.ContainsKey(BitIndex(num10 - 1, 0));
					break;
				case 2:
					flag = slots.ContainsKey(BitIndex(num10 - 1, 1));
					break;
				}
				if (num11 == 1 && !flag)
				{
					flag2 = slots.ContainsKey(BitIndex(num10 - 1, 1));
				}
				if (flag)
				{
					num8 |= (ushort)(1 << item2);
				}
				if (flag2)
				{
					num9 |= (ushort)(1 << item2);
				}
			}
		}
		return JsonSerializer.Serialize(new
		{
			b = (uint)num2,
			e = (uint)FifthColumnBars[num2 - 1],
			h = true,
			l = num6,
			a = num7,
			lp = num8,
			rp = num9,
			n = from kv in slots
				orderby kv.Key
				select new
				{
					m = kv.Value.Node.Id,
					v = ((kv.Value.Node.Values.Count > 0) ? kv.Value.Node.Values : null)
				}
		}, new JsonSerializerOptions
		{
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		});
		int inColumn(int column)
		{
			return slots.Keys.Count((int bit) => ColumnOf(bit) == column);
		}
	}
}
