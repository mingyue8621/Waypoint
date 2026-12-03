#nullable disable warnings
using System.Runtime.CompilerServices;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace Waypoint;

internal sealed record ImportRow(int Line, string Number, string Text, string Note, PackIconKind Icon, Brush Brush, Brush Back, double Opacity)
{
	[CompilerGenerated]
	public void Deconstruct(out int Line, out string Number, out string Text, out string Note, out PackIconKind Icon, out Brush Brush, out Brush Back, out double Opacity)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Expected I4, but got Unknown
		Line = this.Line;
		Number = this.Number;
		Text = this.Text;
		Note = this.Note;
		Icon = (PackIconKind)(int)this.Icon;
		Brush = this.Brush;
		Back = this.Back;
		Opacity = this.Opacity;
	}
}
