#nullable disable warnings
namespace Waypoint;

internal sealed record ModRow(CraftMod Mod, int Pool, string Section, string TierText, string TierHint, string Text, string Detail, double Opacity)
{
	public CraftAnoint? Anoint { get; init; }
}
