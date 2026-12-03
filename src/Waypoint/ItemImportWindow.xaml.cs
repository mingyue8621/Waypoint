#nullable disable warnings
using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Launcher.Core;
using MaterialDesignThemes.Wpf;

namespace Waypoint;

public partial class ItemImportWindow : FormWindow
{
	private readonly CrafterCatalog _catalog;

	private readonly DispatcherTimer _timer;

	private int _version;

	private ImportedItem? _read;

	internal ImportedItem? Imported { get; private set; }

	internal ItemImportWindow(Window owner, CrafterCatalog catalog, string text)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(250L)
		};
		_catalog = catalog;
		InitializeComponent();
		base.Owner = owner;
		_timer.Tick += async delegate
		{
			await Read();
		};
		Source.Text = text;
		base.Loaded += delegate
		{
			KeepOnScreen();
		};
		base.Loaded += async delegate
		{
			Source.Focus();
			await Read();
		};
		base.Closed += delegate
		{
			_timer.Stop();
		};
	}

	private void SourceChanged(object sender, TextChangedEventArgs e)
	{
		AddButton.IsEnabled = false;
		_timer.Stop();
		_timer.Start();
	}

	private async Task Read()
	{
		_timer.Stop();
		int version = ++_version;
		string text = Source.Text;
		if (text.Trim().Length == 0)
		{
			_read = null;
			Result.ItemsSource = null;
			Show(L.Text("Paste the item's text above.", Array.Empty<object>()), "Shell.TextSecondary", (PackIconKind)3988);
			return;
		}
		Show(L.Text("Reading …", Array.Empty<object>()), "Shell.TextSecondary", (PackIconKind)3988);
		var (importedItem, error) = await Task.Run(delegate
		{
			try
			{
				return ((ImportedItem?, ImportException?))(ItemImport.Read(text, _catalog), null);
			}
			catch (ImportException item)
			{
				return ((ImportedItem?, ImportException?))(null, item);
			}
		});
		if (version != _version || !base.IsLoaded)
		{
			return;
		}
		_read = importedItem;
		if ((object)importedItem == null)
		{
			string[] lines = text.ReplaceLineEndings("\n").Split('\n');
			Result.ItemsSource = (from i in Enumerable.Range(0, lines.Length)
				where lines[i].Trim().Length > 0
				select Row(new ImportLine(i, lines[i].TrimEnd(), (i == error.Line) ? ImportStatus.Unmatched : ImportStatus.Skipped, (i == error.Line) ? error.Message : ""))).ToList();
			Show(error.Message, "Shell.Error", (PackIconKind)196);
			AddButton.IsEnabled = false;
			return;
		}
		Result.ItemsSource = importedItem.Lines.Select(Row).ToList();
		int count = importedItem.Unmatched.Count;
		if (count == 0)
		{
			Show(L.Text("{0}: {1} modifiers, every line found.", new object[2]
			{
				importedItem.Name,
				importedItem.Item.Mods.Count
			}), "Shell.Good", (PackIconKind)1691);
		}
		else
		{
			Show(L.Text("{0}: {1} modifiers. {2} lines are left out (red): the crafter has no modifier worded so.", new object[3]
			{
				importedItem.Name,
				importedItem.Item.Mods.Count,
				count
			}), "Shell.Warning", (PackIconKind)205);
		}
		AddButton.IsEnabled = true;
	}

	private void Show(string text, string brush, PackIconKind icon)
	{
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		Summary.Text = text;
		TextBlock summary = Summary;
		Brush foreground = (((Control)(object)SummaryIcon).Foreground = Theme.Brush(brush));
		summary.Foreground = foreground;
		SummaryIcon.Kind = icon;
	}

	static ImportRow Row(ImportLine line)
	{
		var (icon, brush) = line.Status switch
		{
			ImportStatus.Mod => (PackIconKind.CheckCircleOutline, Theme.Brush("Shell.Good")),
			ImportStatus.Used => (PackIconKind.Check, Theme.Brush("Shell.TextSecondary")),
			ImportStatus.Unmatched => (PackIconKind.AlertCircleOutline, Theme.Brush("Shell.Error")),
			_ => (PackIconKind.Minus, Theme.Brush("Shell.TextSecondary")),
		};
		Brush back = Brushes.Transparent;
		if (line.Status == ImportStatus.Unmatched)
		{
			var tint = new SolidColorBrush(((SolidColorBrush)Theme.Brush("Shell.Error")).Color) { Opacity = .14 };
			tint.Freeze();
			back = tint;
		}
		return new ImportRow(line.Number, (line.Number + 1).ToString(), line.Text, line.Note, icon, brush, back, line.Status == ImportStatus.Skipped ? .55 : 1);
	}

	private void ResultChosen(object sender, SelectionChangedEventArgs e)
	{
		if (Result.SelectedItem is ImportRow importRow && importRow.Line < Source.LineCount)
		{
			int characterIndexFromLineIndex = Source.GetCharacterIndexFromLineIndex(importRow.Line);
			if (characterIndexFromLineIndex >= 0)
			{
				Source.Select(characterIndexFromLineIndex, Source.GetLineText(importRow.Line).TrimEnd(new char[2] { '\r', '\n' }).Length);
				Source.ScrollToLine(importRow.Line);
			}
		}
	}

	private void AddClicked(object sender, RoutedEventArgs e)
	{
		if ((object)_read != null)
		{
			Imported = _read;
			base.DialogResult = true;
		}
	}

}
