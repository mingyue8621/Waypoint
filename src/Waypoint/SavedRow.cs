#nullable disable warnings
using System.Runtime.CompilerServices;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace Waypoint;

internal sealed record SavedRow(CraftedItem Item, PackIconKind Icon, string Name, string Detail, Brush Brush)
{
	[CompilerGenerated]
	public void Deconstruct(out CraftedItem Item, out PackIconKind Icon, out string Name, out string Detail, out Brush Brush)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected I4, but got Unknown
		Item = this.Item;
		Icon = (PackIconKind)(int)this.Icon;
		Name = this.Name;
		Detail = this.Detail;
		Brush = this.Brush;
	}
}
