#nullable disable warnings
using System;
using System.Collections.Generic;

namespace Waypoint;

internal sealed record CraftUnique(string Name, string Base, int Level, bool Corrupted, bool Mirrored, int Influences, int Fractured, bool EncounterOnly, IReadOnlyList<string> Mods, IReadOnlyList<string> Implicits, IReadOnlyList<(string Name, string? Base, IReadOnlyList<string> Mods)> Variants)
{
	public string? Zh { get; init; }

	public int RandomCount { get; init; }

	public string? RandomPool { get; init; }

	public IReadOnlyList<string> RandomMods { get; set; } = Array.Empty<string>();
}
