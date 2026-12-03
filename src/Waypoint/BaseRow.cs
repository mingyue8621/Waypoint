#nullable disable warnings
using System.Runtime.CompilerServices;
using MaterialDesignThemes.Wpf;

namespace Waypoint;

internal sealed record BaseRow(CraftBase Base, PackIconKind Icon, string Name, string Detail)
{
	public CraftUnique? Unique { get; init; }

	public CraftGem? Gem { get; init; }

	[CompilerGenerated]
	public void Deconstruct(out CraftBase Base, out PackIconKind Icon, out string Name, out string Detail)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected I4, but got Unknown
		Base = this.Base;
		Icon = (PackIconKind)(int)this.Icon;
		Name = this.Name;
		Detail = this.Detail;
	}
}
