#nullable disable warnings
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Launcher.Core;
using MaterialDesignThemes.Wpf;

namespace Waypoint;

public partial class ItemCrafterWindow : FormWindow
{
	private sealed record GiveRow(CraftGive Give, string Name, string Detail)
	{
		public int Amount { get; set; } = 1;
	}

	private sealed record SoulCoreRow(CraftGem Gem, string Title, string Detail);

	private sealed record ModKindChoice(string Label, string Pool, string Section, Func<CraftMod, bool> Filter)
	{
		public bool IsHeader { get; init; }

		public override string ToString()
		{
			return Label;
		}
	}

	private sealed record AffixSourceChoice(string Label, string Pool)
	{
		public override string ToString()
		{
			return Label;
		}
	}

	private readonly Shared? _shared;

	private CrafterCatalog? _catalog;

	private CrafterLanguage? _display;

	private CraftBase? _base;

	private CraftedItem _item;

	private List<CraftedItem> _saved;

	private string? _class;

	private bool _updating;

	private readonly Dictionary<string, ToggleButton> _classButtons;

	private readonly Dictionary<string, ToggleButton> _stateButtons;

	private readonly Dictionary<string, RadioButton> _rarityButtons;

	private Popup? _cruciblePicker;

	private TextBox? _crucibleSearch;

	private ListBox? _crucibleList;

	private int _crucibleColumn;

	private IReadOnlyList<CruciblePickRow>? _cruciblePicks;

	private CheckBox? _crucibleUnlimited;

	private ToggleButton? _affixPrefixButton;

	private ToggleButton? _affixSuffixButton;

	private ComboBox? _affixSource;

	private FrameworkElement? _affixRow;

	private ModKindChoice? _lastKind;

	private static readonly string[] Rarities = new string[3] { "normal", "magic", "rare" };

	private static readonly string[] Influences = new string[6] { "shaper", "elder", "crusader", "redeemer", "hunter", "warlord" };

	private static readonly string[] States;

	private static readonly HashSet<string> CrucibleClasses;

	private string? _giveClass;

	private static readonly string[] GiveClassOrder;

	private int _soulColour;

	private static readonly string[] ClassOrder;

	private bool _uniquesMode;

	private bool _gemsMode;

	private const string BaseEnchants = "enchants";

	private const string AffixPick = "affix";

	private const string AnyPrefix = "__anyp";

	private const string AnySuffix = "__anys";

	private static readonly string[] AffixExtPools;

	private ItemContainerGenerator? _kindHeaders;

	private string _currentPool;

	private TextBlock? _crucibleHead;

	private Dictionary<int, CraftAnoint> _anointByGraph;

	private bool GemMode
	{
		get
		{
			if (_catalog != null)
			{
				return _catalog.Gems.Any((CraftGem g) => g.Id == _item.Base);
			}
			return false;
		}
	}

	private int AffixLimit
	{
		get
		{
			string rarity = _item.Rarity;
			if (!(rarity == "magic"))
			{
				if (rarity == "rare")
				{
					string text = _base?.Class;
					bool flag = ((text == "Jewel" || text == "AbyssJewel") ? true : false);
					return flag ? 2 : 3;
				}
				return 0;
			}
			return 1;
		}
	}

	private bool CrucibleCapable
	{
		get
		{
			CraftBase craftBase = _base;
			if ((object)craftBase != null)
			{
				return CrucibleClasses.Contains(craftBase.Class);
			}
			return false;
		}
	}

	internal ItemCrafterWindow(Shared? shared = null)
	{
		//IL_025e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0263: Unknown result type (might be due to invalid IL or missing references)
		//IL_027d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0282: Unknown result type (might be due to invalid IL or missing references)
		_item = new CraftedItem();
		_saved = CraftedItems.Load();
		_classButtons = new Dictionary<string, ToggleButton>();
		_stateButtons = new Dictionary<string, ToggleButton>();
		_rarityButtons = new Dictionary<string, RadioButton>();
		_soulColour = 1;
		_currentPool = "";
		_anointByGraph = new Dictionary<int, CraftAnoint>();
		_shared = shared;
		base.Standalone = true;
		_updating = true;
		InitializeComponent();
		EnsureAffixRow();
		_updating = false;
		string[] rarities = Rarities;
		foreach (string text in rarities)
		{
			RadioButton radioButton = new RadioButton
			{
				Style = (Style)FindResource("MaterialDesignTabRadioButton"),
				Padding = new Thickness(16.0, 6.0, 16.0, 6.0),
				Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
				Tag = text
			};
			radioButton.Checked += RarityChosen;
			_rarityButtons[text] = radioButton;
			RarityButtons.Children.Add(radioButton);
		}
		rarities = States;
		foreach (string text2 in rarities)
		{
			ToggleButton toggleButton = new ToggleButton
			{
				Style = (Style)FindResource("Crafter.Chip"),
				Tag = text2
			};
			toggleButton.Checked += StateClicked;
			toggleButton.Unchecked += StateClicked;
			_stateButtons[text2] = toggleButton;
			StateButtons.Children.Add(toggleButton);
		}
		ToggleButton toggleButton2 = new ToggleButton
		{
			Style = (Style)FindResource("Crafter.Chip"),
			Tag = "relic"
		};
		toggleButton2.Checked += RelicChanged;
		toggleButton2.Unchecked += RelicChanged;
		_stateButtons["relic"] = toggleButton2;
		StateButtons.Children.Add(toggleButton2);
		ShowLanguage();
		ShowSaved();
		double minWidth = base.MinWidth;
		Rect workArea = SystemParameters.WorkArea;
		base.MinWidth = Math.Min(minWidth, workArea.Width);
		double minHeight = base.MinHeight;
		workArea = SystemParameters.WorkArea;
		base.MinHeight = Math.Min(minHeight, workArea.Height);
		base.KeyDown += WindowKeyDown;
		base.Loaded += delegate
		{
			KeepOnScreen();
		};
		base.Loaded += async delegate
		{
			await LoadCatalog();
		};
		L.Current.PropertyChanged += LanguageChanged;
		Theme.Changed += ThemeChanged;
		base.Closed += delegate
		{
			L.Current.PropertyChanged -= LanguageChanged;
			Theme.Changed -= ThemeChanged;
		};
	}

	private void LanguageChanged(object? sender, PropertyChangedEventArgs e)
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)delegate
		{
			ShowLanguage();
			if (_catalog != null)
			{
				LoadDisplayLanguage();
			}
			if (_affixPrefixButton != null)
			{
				_affixPrefixButton.Content = L.Text("Prefix", Array.Empty<object>());
			}
			if (_affixSuffixButton != null)
			{
				_affixSuffixButton.Content = L.Text("Suffix", Array.Empty<object>());
			}
			if (_crucibleUnlimited != null)
			{
				_crucibleUnlimited.Content = L.Text("Unlimited", Array.Empty<object>());
			}
			ShowClasses();
			ShowBases();
			ShowModKinds();
			ShowItem();
			ShowSaved();
		}, Array.Empty<object>());
	}

	private void ThemeChanged()
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)delegate
		{
			ShowItem();
			ShowSaved();
		}, Array.Empty<object>());
	}

	private void ShowLanguage()
	{
		_rarityButtons["normal"].Content = L.Text("Normal", Array.Empty<object>());
		_rarityButtons["magic"].Content = L.Text("Magic", Array.Empty<object>());
		_rarityButtons["rare"].Content = L.Text("Rare", Array.Empty<object>());
		foreach (var (state, toggleButton2) in _stateButtons)
		{
			toggleButton2.Content = StateName(state);
		}
		ImportTranslationsButton.Visibility = ((CrafterLanguage.HasBundledCatalog(L.Current.Language)) ? Visibility.Visible : Visibility.Collapsed);
	}

	private void ImportTranslations(object sender, RoutedEventArgs e)
	{
		Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
		{
			Title = L.Text("Choose an item translation catalog", Array.Empty<object>()),
			Filter = L.Text("Item translation catalogs", Array.Empty<object>()) + " (*.jsonl)|*.jsonl|" + L.Text("All files", Array.Empty<object>()) + " (*.*)|*.*"
		};
		if (openFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			int num = CrafterLanguage.ImportFile(openFileDialog.FileName, L.Current.Language);
			if (_catalog != null)
			{
				LoadDisplayLanguage();
				ShowClasses();
				ShowBases();
				ShowModKinds();
				ShowItem();
				ShowSaved();
			}
			Status(L.Text("Imported {0:N0} item translation entries.", new object[1] { num }));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is System.Text.Json.JsonException || ex is KeyNotFoundException || ex is FormatException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			Status(L.Text("Could not import item translations: {0}", new object[1] { ex.Message }), error: true);
		}
	}

	private static string StateName(string state)
	{
		return state switch
		{
			"corrupted" => L.Text("Corrupted", Array.Empty<object>()), 
			"mirrored" => L.Text("Mirrored", Array.Empty<object>()), 
			"split" => L.Text("Split", Array.Empty<object>()), 
			"synthesised" => L.Text("Synthesised", Array.Empty<object>()), 
			"shaper" => L.Text("Shaper", Array.Empty<object>()), 
			"elder" => L.Text("Elder", Array.Empty<object>()), 
			"crusader" => L.Text("Crusader", Array.Empty<object>()), 
			"redeemer" => L.Text("Redeemer", Array.Empty<object>()), 
			"hunter" => L.Text("Hunter", Array.Empty<object>()), 
			"warlord" => L.Text("Warlord", Array.Empty<object>()), 
			"searing" => L.Text("Searing Exarch", Array.Empty<object>()), 
			"eater" => L.Text("Eater of Worlds", Array.Empty<object>()), 
			"relic" => L.Text("Gilded", Array.Empty<object>()), 
			_ => state, 
		};
	}

	private async Task LoadCatalog()
	{
		Loading.Visibility = Visibility.Visible;
		Loading.Text = L.Text("Reading the item data from the Gateway …", Array.Empty<object>());
		Status(L.Text("Reading the item data from the Gateway …", Array.Empty<object>()));
		try
		{
			_catalog = await CrafterCatalog.LoadAsync();
			_anointByGraph = (from a in _catalog.Anoints.Values.SelectMany((IReadOnlyList<CraftAnoint> list) => list)
				where a.Mod == null || a.Mod.Length == 0
				group a by a.GraphId).ToDictionary((IGrouping<int, CraftAnoint> g) => g.Key, (IGrouping<int, CraftAnoint> g) => g.First());
			LoadDisplayLanguage();
		}
		catch (Exception ex) when (((ex is IOException || ex is InvalidOperationException || ex is TimeoutException || ex is Win32Exception || ex is JsonException || ex is KeyNotFoundException) ? 1 : 0) != 0)
		{
			Loading.Text = L.Text("The item data could not be read: {0}", new object[1] { ex.Message });
			Status(Loading.Text, error: true);
			return;
		}
		Loading.Visibility = Visibility.Collapsed;
		ShowClasses();
		ShowBases();
		ShowModKinds();
		ShowItem();
		ShowSaved();
		Status(L.Text("{0} bases and {1} modifiers. Choose a base, add modifiers, then save it or give it to the character in game.", new object[2]
		{
			_catalog.Bases.Count,
			_catalog.Mods.Count
		}));
		if (_saved.Count > 0)
		{
			SavedPage.IsChecked = true;
		}
	}

	private void LoadDisplayLanguage()
	{
		CrafterLanguage display = (_display = CrafterLanguage.Load(_catalog));
		_updating = true;
		NameFirst.ItemsSource = Words(1);
		NameSecond.ItemsSource = Words(2);
		ComboBox nameFirst = NameFirst;
		string displayMemberPath = (NameSecond.DisplayMemberPath = "Text");
		nameFirst.DisplayMemberPath = displayMemberPath;
		_updating = false;
		List<RareWordRow> Words(int list)
		{
			return (from w in _catalog.Words
				where w.List == list
				select new RareWordRow(w.Key, display.WordText(w))).OrderBy<RareWordRow, string>((RareWordRow w) => w.Text.Trim(), StringComparer.Create(L.Current.Culture, ignoreCase: true)).ToList();
		}
	}

	private void PageChanged(object sender, RoutedEventArgs e)
	{
		if (BasesView != null)
		{
			BasesView.Visibility = ((BasesPage.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
			ModsView.Visibility = ((ModsPage.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
			SavedView.Visibility = ((SavedPage.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
			if (UniquesView != null)
			{
				UniquesView.Visibility = ((UniquesPage.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
			}
			if (ModsPage.IsChecked == true)
			{
				ShowMods();
			}
			if (UniquesPage.IsChecked == true)
			{
				ShowGiveClasses();
				ShowUniques();
			}
		}
	}

	private void UniqueSearchChanged(object sender, TextChangedEventArgs e)
	{
		ShowUniques();
	}

	private void ShowUniques()
	{
		if (_catalog == null || UniqueList == null || UniquesView == null || UniquesView.Visibility != Visibility.Visible)
		{
			return;
		}
		string text = UniqueSearch.Text.Trim();
		List<GiveRow> list = new List<GiveRow>();
		foreach (CraftGive gife in _catalog.Gives)
		{
			if (_giveClass != null && gife.Class != _giveClass)
			{
				continue;
			}
			string text2 = gife.Zh ?? gife.Name;
			string text3 = GiveClassName(gife.Class);
			if (text.Length <= 0 || Matches(text2, text) || Matches(gife.Name, text) || Matches(text3, text))
			{
				list.Add(new GiveRow(gife, text2, text3));
				if (list.Count > 3000)
				{
					break;
				}
			}
		}
		UniqueList.ItemsSource = list;
		UniqueHint.Text = ((_catalog.Gives.Count == 0) ? L.Text("No stackable items in the catalog: the server's export is older than this page.", Array.Empty<object>()) : L.Text("{0} items. Type an amount, the + button hands that many to the character in game.", new object[1] { list.Count }));
	}

	private void ShowGiveClasses()
	{
		if (_catalog == null || GiveClasses == null)
		{
			return;
		}
		GiveClasses.Children.Clear();
		foreach (string c in _catalog.Gives.Select((CraftGive g) => g.Class).Distinct<string>(StringComparer.Ordinal).OrderBy(delegate(string value)
		{
			int num = Array.IndexOf(GiveClassOrder, value);
			return (num < 0) ? 100 : num;
		})
			.ThenBy<string, string>((string result) => result, StringComparer.Ordinal)
			.Prepend(""))
		{
			ToggleButton toggleButton = new ToggleButton
			{
				Style = (Style)FindResource("Crafter.Chip"),
				Tag = c,
				IsChecked = ((_giveClass ?? "") == c),
				Content = ((c.Length == 0) ? L.Text("All", Array.Empty<object>()) : GiveClassName(c))
			};
			toggleButton.Click += delegate
			{
				_giveClass = ((c.Length == 0) ? null : c);
				ShowUniques();
				ShowGiveClasses();
			};
			GiveClasses.Children.Add(toggleButton);
		}
	}

	private static string GiveClassName(string c)
	{
		return c switch
		{
			"StackableCurrency" => L.Text("Currency", Array.Empty<object>()), 
			"DelveStackableSocketableCurrency" => L.Text("Delve socketables", Array.Empty<object>()), 
			"Incubator" => L.Text("Incubators", Array.Empty<object>()), 
			"MapFragment" => L.Text("Map fragments", Array.Empty<object>()), 
			"MiscMapItem" => L.Text("Misc map items", Array.Empty<object>()), 
			"Essence" => L.Text("Essences", Array.Empty<object>()), 
			"LabyrinthTrinket" => L.Text("Labyrinth trinkets", Array.Empty<object>()), 
			"LabyrinthMapItem" => L.Text("Labyrinth items", Array.Empty<object>()), 
			"Leaguestone" => L.Text("Leaguestones", Array.Empty<object>()), 
			"MemoryLine" => L.Text("Memory lines", Array.Empty<object>()), 
			"Currency" => L.Text("Currency", Array.Empty<object>()), 
			"AtlasUpgradeItem" => L.Text("Atlas upgrade items", Array.Empty<object>()), 
			"Breachstone" => L.Text("Breachstones", Array.Empty<object>()), 
			"DivinationCard" => L.Text("Divination cards", Array.Empty<object>()), 
			"ExpeditionLogbook" => L.Text("Expedition logbooks", Array.Empty<object>()), 
			"Gold" => L.Text("Gold", Array.Empty<object>()), 
			"IncubatorStackable" => L.Text("Incubators", Array.Empty<object>()), 
			"InstanceLocalItem" => L.Text("Local items", Array.Empty<object>()), 
			"UniqueFragment" => L.Text("Unique fragments", Array.Empty<object>()), 
			"VaultKey" => L.Text("Vault keys", Array.Empty<object>()), 
			_ => c, 
		};
	}

	private async void GiveRowClicked(object sender, RoutedEventArgs e)
	{
		if (((FrameworkElement)sender).Tag is GiveRow giveRow)
		{
			int num = Math.Clamp(giveRow.Amount, 1, Math.Max(1, giveRow.Give.MaxStack));
			CraftedItem spec = new CraftedItem
			{
				Base = giveRow.Give.Id,
				Rarity = "normal",
				Amount = num,
				ItemLevel = 1
			};
			await GiveSpec(spec, L.Text("Giving {0} …", new object[1] { $"{giveRow.Name} ×{num}" }));
		}
	}

	private void AmountToggled(object sender, RoutedEventArgs e)
	{
	}

	private void StartUnique(CraftUnique u)
	{
		if (_catalog == null)
		{
			return;
		}
		CraftBase craftBase = _catalog.Bases.FirstOrDefault((CraftBase b) => b.Id == u.Base);
		if ((object)craftBase == null)
		{
			Status(L.Text("The base of {0} is not craftable here", new object[1] { u.Name }), error: true);
			return;
		}
		List<CraftedMod> list = new List<CraftedMod>();
		foreach (string @implicit in u.Implicits)
		{
			CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault(@implicit);
			if ((object)valueOrDefault != null)
			{
				list.Add(NewMod(valueOrDefault, "implicit"));
			}
		}
		foreach (string mod in u.Mods)
		{
			CraftMod valueOrDefault2 = _catalog.Mods.GetValueOrDefault(mod);
			if ((object)valueOrDefault2 != null)
			{
				list.Add(NewMod(valueOrDefault2, "explicit"));
			}
		}
		(string, string, IReadOnlyList<string>)? tuple = ((u.Variants.Count > 0) ? new(string, string, IReadOnlyList<string>)?(u.Variants[0]) : (((string, string, IReadOnlyList<string>)?)null));
		if (tuple.HasValue)
		{
			foreach (string item in tuple.GetValueOrDefault().Item3)
			{
				CraftMod valueOrDefault3 = _catalog.Mods.GetValueOrDefault(item);
				if ((object)valueOrDefault3 != null)
				{
					list.Add(NewMod(valueOrDefault3, "explicit"));
				}
			}
		}
		if (u.RandomCount > 0)
		{
			list.AddRange(_catalog.RandomMods(u, craftBase));
		}
		_item = new CraftedItem
		{
			Label = u.Name,
			Base = u.Base,
			Rarity = "unique",
			Unique = u.Name,
			Variant = tuple?.Item1,
			ItemLevel = Math.Clamp(u.Level, 1, 100),
			Identified = true,
			Mods = list
		};
		ApplyUniqueStates(u);
		_base = craftBase;
		_item.Base = u.Base;
		_item.Rarity = "unique";
		_item.Unique = u.Name;
		_item.Mods = list.ToList();
		ShowItem();
		Status(L.Text("Started {0}: its own modifiers came with it — give it, or keep editing.", new object[1] { u.Name }));
	}

	private void ApplyUniqueStates(CraftUnique u)
	{
		_item.States = new List<string>();
		if (u.Corrupted)
		{
			_item.States.Add("corrupted");
		}
		if (u.Mirrored)
		{
			_item.States.Add("mirrored");
		}
		for (int i = 0; i < Influences.Length; i++)
		{
			if ((u.Influences & (1 << i)) != 0)
			{
				_item.States.Add(Influences[i]);
			}
		}
	}

	private void StartGem(CraftGem gem)
	{
		if (_catalog != null)
		{
			string zh = gem.Zh;
			string text = ((zh != null && zh.Length > 0) ? zh : gem.Name);
			CraftBase craftBase = _catalog.Bases.FirstOrDefault((CraftBase b) => b.Id == gem.Id);
			_base = craftBase ?? new CraftBase(gem.Id, text, gem.Class, 1, 1, gem.MaxLevel, new List<int>(new int[3]), 0, Quality: true, Array.Empty<string>(), new Dictionary<string, int>(), Array.Empty<CraftEnchant>());
			_item = new CraftedItem
			{
				Label = text,
				Base = gem.Id,
				Rarity = "normal",
				ItemLevel = 1,
				GemLevel = 20,
				GemVariant = 0,
				Quality = 20,
				Mods = new List<CraftedMod>()
			};
			ShowItem();
			Status(L.Text("Started {0}: set its level and quality, add soul-core supports if you want.", new object[1] { text }));
		}
	}

	private void ShowModPicker(object sender, RoutedEventArgs e)
	{
		ModsPage.IsChecked = true;
	}

	private void GemLevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_updating)
		{
			_item.GemLevel = (int)GemLevelSlider.Value;
			_updating = true;
			GemLevelBox.Text = _item.GemLevel.ToString();
			_updating = false;
			ShowPreview();
		}
	}

	private void GemQualityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_updating)
		{
			_item.Quality = (int)GemQualitySlider.Value;
			_updating = true;
			GemQualityBox.Text = _item.Quality.ToString();
			_updating = false;
			ShowPreview();
		}
	}

	private void GemLevelTyped(object sender, RoutedEventArgs e)
	{
		if (!int.TryParse(GemLevelBox.Text, out var result))
		{
			GemLevelBox.Text = (_item.GemLevel ?? 20).ToString();
			return;
		}
		_item.GemLevel = Math.Max(1, result);
		_updating = true;
		GemLevelSlider.Value = Math.Clamp(result, 1, 20);
		_updating = false;
		ShowPreview();
	}

	private void GemQualityTyped(object sender, RoutedEventArgs e)
	{
		if (!int.TryParse(GemQualityBox.Text, out var result))
		{
			GemQualityBox.Text = _item.Quality.ToString();
			return;
		}
		_item.Quality = Math.Max(0, result);
		_updating = true;
		GemQualitySlider.Value = Math.Clamp(result, 0, 20);
		_updating = false;
		ShowPreview();
	}

	private void GemNumberKeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Invalid comparison between Unknown and I4
		if ((int)e.Key == 6)
		{
			if (sender == GemLevelBox)
			{
				GemLevelTyped(sender, e);
			}
			else
			{
				GemQualityTyped(sender, e);
			}
			e.Handled = true;
		}
	}

	private void ShowSoulCore()
	{
		if (_catalog == null)
		{
			return;
		}
		if (SoulCoreChips.Children.Count == 0)
		{
			(int, string)[] array = new(int, string)[3]
			{
				(1, L.Text("Strength", Array.Empty<object>())),
				(2, L.Text("Dexterity", Array.Empty<object>())),
				(3, L.Text("Intelligence", Array.Empty<object>()))
			};
			for (int i = 0; i < array.Length; i++)
			{
				(int, string) tuple = array[i];
				int colour = tuple.Item1;
				string item = tuple.Item2;
				ToggleButton toggleButton = new ToggleButton
				{
					Style = (Style)FindResource("Crafter.Chip"),
					Tag = colour,
					Content = item
				};
				toggleButton.Checked += delegate
				{
					if (!_updating)
					{
						_soulColour = colour;
						ShowSoulCore();
					}
				};
				SoulCoreChips.Children.Add(toggleButton);
			}
		}
		_updating = true;
		foreach (ToggleButton child in SoulCoreChips.Children)
		{
			child.IsChecked = (int)child.Tag == _soulColour;
		}
		_updating = false;
		int? gemSupport = _item.GemSupport;
		object obj2;
		if (gemSupport.HasValue)
		{
			int index = gemSupport.GetValueOrDefault();
			if (index > 0)
			{
				obj2 = _catalog.Gems.FirstOrDefault((CraftGem g) => g.SupportIndex == index);
				goto IL_01e2;
			}
		}
		obj2 = null;
		goto IL_01e2;
		IL_01e2:
		CraftGem craftGem = (CraftGem)obj2;
		SoulCoreChosen.Visibility = (((object)craftGem == null) ? Visibility.Collapsed : Visibility.Visible);
		if ((object)craftGem != null)
		{
			SoulCoreChosenName.Text = craftGem.Zh ?? craftGem.Name;
			SoulCoreChosenDetail.Text = L.Text("level 1 · the gem is corrupted", Array.Empty<object>());
		}
		bool flag = _catalog.Gems.Any((CraftGem g) => g.Support && g.SupportIndex > 0);
		SoulCoreHint.Text = (flag ? L.Text("A Soul Core imbues one support into a level-20 uncorrupted gem, at level 1: the gem is corrupted by it and takes no other.", Array.Empty<object>()) : L.Text("The Gateway's catalog does not name support indexes yet: restart it after rebuilding (live.ps1), then reopen the editor.", Array.Empty<object>()));
		ShowSoulCoreList();
	}

	private void ShowSoulCoreList()
	{
		if (_catalog != null)
		{
			string search = SoulCoreSearch.Text.Trim();
			List<SoulCoreRow> list = (from g in _catalog.Gems.Where((CraftGem g) => g.Support && g.Colour == _soulColour && g.SupportIndex > 0 && !string.IsNullOrWhiteSpace(g.Zh)).OrderBy<CraftGem, string>((CraftGem g) => g.Zh, StringComparer.CurrentCulture)
				select new SoulCoreRow(g, g.Zh, g.Name) into r
				where search.Length == 0 || Matches(r.Title + " " + r.Detail, search)
				select r).ToList();
			SoulCoreList.ItemsSource = list;
			SoulCoreCount.Text = L.Text("{0} supports", new object[1] { list.Count });
		}
	}

	private void SoulCoreSearchChanged(object sender, TextChangedEventArgs e)
	{
		ShowSoulCoreList();
	}

	private void ChooseSoulCoreClicked(object sender, RoutedEventArgs e)
	{
		if (((FrameworkElement)sender).Tag is SoulCoreRow row)
		{
			ChooseSoulCore(row);
		}
	}

	private void SoulCoreDoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (!(e.OriginalSource is Button) && SoulCoreList.SelectedItem is SoulCoreRow row)
		{
			ChooseSoulCore(row);
		}
	}

	private void SoulCoreKeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Invalid comparison between Unknown and I4
		if ((int)e.Key == 6 && SoulCoreList.SelectedItem is SoulCoreRow row)
		{
			ChooseSoulCore(row);
			e.Handled = true;
		}
	}

	private void ChooseSoulCore(SoulCoreRow row)
	{
		_item.Mods.RemoveAll((CraftedMod m) => m.Id.StartsWith("UniqueTreeWeaponTreeSupport", StringComparison.Ordinal));
		_item.GemSupport = row.Gem.SupportIndex;
		if (!_item.States.Contains("corrupted"))
		{
			_item.States.Add("corrupted");
		}
		ShowItem();
		Status(L.Text("Soul Core: {0} at level 1.", new object[1] { row.Title }));
	}

	private void ClearSoulCoreSupport(object sender, RoutedEventArgs e)
	{
		_item.GemSupport = null;
		_item.Mods.RemoveAll((CraftedMod m) => m.Id.StartsWith("UniqueTreeWeaponTreeSupport", StringComparison.Ordinal));
		ShowItem();
		Status(L.Text("Soul Core support removed.", Array.Empty<object>()));
	}

	private static PackIconKind IconOf(string itemClass)
	{
		//IL_05d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_053b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0530: Unknown result type (might be due to invalid IL or missing references)
		//IL_0571: Unknown result type (might be due to invalid IL or missing references)
		//IL_051a: Unknown result type (might be due to invalid IL or missing references)
		//IL_04f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0589: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_04e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0551: Unknown result type (might be due to invalid IL or missing references)
		//IL_0546: Unknown result type (might be due to invalid IL or missing references)
		//IL_0561: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_04cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0591: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0599: Unknown result type (might be due to invalid IL or missing references)
		//IL_0559: Unknown result type (might be due to invalid IL or missing references)
		//IL_0569: Unknown result type (might be due to invalid IL or missing references)
		//IL_0525: Unknown result type (might be due to invalid IL or missing references)
		//IL_0581: Unknown result type (might be due to invalid IL or missing references)
		//IL_050f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0579: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0504: Unknown result type (might be due to invalid IL or missing references)
		switch (itemClass)
		{
		case "Ring":
			return (PackIconKind)5729;
		case "Amulet":
			return (PackIconKind)4823;
		case "Belt":
			return (PackIconKind)5876;
		case "Helmet":
			return (PackIconKind)3663;
		case "Body Armour":
			return (PackIconKind)6969;
		case "Gloves":
			return (PackIconKind)4638;
		case "Boots":
			return (PackIconKind)6048;
		case "Shield":
			return (PackIconKind)5991;
		case "Quiver":
			return (PackIconKind)562;
		case "Bow":
			return (PackIconKind)1132;
		case "Wand":
			return (PackIconKind)4390;
		case "Staff":
		case "Warstaff":
			return (PackIconKind)4390;
		case "Sceptre":
			return (PackIconKind)2240;
		case "One Hand Mace":
		case "Two Hand Mace":
			return (PackIconKind)4387;
		case "One Hand Axe":
			return (PackIconKind)681;
		case "Two Hand Axe":
			return (PackIconKind)682;
		case "One Hand Sword":
			return (PackIconKind)6498;
		case "Two Hand Sword":
			return (PackIconKind)6499;
		case "Thrusting One Hand Sword":
			return (PackIconKind)6283;
		case "Dagger":
		case "Rune Dagger":
			return (PackIconKind)4143;
		case "Claw":
			return (PackIconKind)5164;
		case "LifeFlask":
			return (PackIconKind)1126;
		case "ManaFlask":
			return (PackIconKind)1124;
		case "HybridFlask":
			return (PackIconKind)3092;
		case "UtilityFlask":
			return (PackIconKind)3087;
		case "Jewel":
			return (PackIconKind)2413;
		case "AbyssJewel":
			return (PackIconKind)2415;
		case "Map":
			return (PackIconKind)4457;
		case "MapKey":
			return (PackIconKind)4093;
		case "FishingRod":
			return (PackIconKind)3838;
		default:
			return (PackIconKind)387;
		}
	}

	private string ClassName(string itemClass)
	{
		return _display?.ClassName(itemClass) ?? itemClass;
	}

	private string BaseName(CraftBase item)
	{
		return _display?.BaseName(item) ?? item.Name;
	}

	private static bool Matches(string source, string query)
	{
		return source.Contains(query, StringComparison.OrdinalIgnoreCase);
	}

	private void ShowClasses()
	{
		//IL_025f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0264: Unknown result type (might be due to invalid IL or missing references)
		//IL_026f: Unknown result type (might be due to invalid IL or missing references)
		//IL_027e: Expected O, but got Unknown
		//IL_027e: Unknown result type (might be due to invalid IL or missing references)
		//IL_028d: Expected O, but got Unknown
		//IL_0292: Expected O, but got Unknown
		//IL_011d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0122: Unknown result type (might be due to invalid IL or missing references)
		//IL_012c: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Unknown result type (might be due to invalid IL or missing references)
		//IL_014c: Expected O, but got Unknown
		//IL_014c: Unknown result type (might be due to invalid IL or missing references)
		//IL_015b: Expected O, but got Unknown
		//IL_0160: Expected O, but got Unknown
		if (_catalog == null)
		{
			return;
		}
		ClassButtons.Children.Clear();
		_classButtons.Clear();
		foreach (string item in _catalog.Classes.Keys.OrderBy(delegate(string c)
		{
			int num = Array.IndexOf(ClassOrder, c);
			return (num < 0) ? 100 : num;
		}).ThenBy<string, string>((string c) => c, StringComparer.Ordinal).Prepend(""))
		{
			ToggleButton obj = new ToggleButton
			{
				Style = (Style)FindResource("Crafter.Chip"),
				Width = 38.0,
				Height = 34.0,
				Padding = new Thickness(0.0),
				Tag = item,
				IsChecked = (!_gemsMode && (_class ?? "") == item)
			};
			PackIcon val = new PackIcon
			{
				Kind = (PackIconKind)((item.Length == 0) ? 7150 : ((int)IconOf(item)))
			};
			((FrameworkElement)val).Width = 20.0;
			((FrameworkElement)val).Height = 20.0;
			obj.Content = (object)val;
			obj.ToolTip = ((item.Length == 0) ? L.Text("All classes", Array.Empty<object>()) : ClassName(item));
			ToggleButton toggleButton = obj;
			AutomationProperties.SetName((DependencyObject)(object)toggleButton, (string)toggleButton.ToolTip);
			toggleButton.Click += ClassClicked;
			_classButtons[item] = toggleButton;
			ClassButtons.Children.Add(toggleButton);
		}
		ToggleButton obj2 = new ToggleButton
		{
			Style = (Style)FindResource("Crafter.Chip"),
			Width = 38.0,
			Height = 34.0,
			Padding = new Thickness(0.0),
			Tag = "skillgems",
			IsChecked = _gemsMode,
			IsEnabled = !_uniquesMode
		};
		PackIcon val2 = new PackIcon
		{
			Kind = (PackIconKind)2415
		};
		((FrameworkElement)val2).Width = 20.0;
		((FrameworkElement)val2).Height = 20.0;
		obj2.Content = (object)val2;
		obj2.ToolTip = L.Text("Skill gems", Array.Empty<object>());
		obj2.Cursor = Cursors.Hand;
		ToggleButton toggleButton2 = obj2;
		AutomationProperties.SetName((DependencyObject)(object)toggleButton2, (string)toggleButton2.ToolTip);
		toggleButton2.Click += GemsClicked;
		_classButtons["skillgems"] = toggleButton2;
		ClassButtons.Children.Add(toggleButton2);
		CheckBox checkBox = new CheckBox
		{
			Style = (Style)(TryFindResource("MaterialDesignCheckBox") ?? TryFindResource("Crafter.Chip")),
			Content = L.Text("Legendary mode", Array.Empty<object>()),
			IsChecked = _uniquesMode,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Cursor = Cursors.Hand,
			ToolTip = L.Text("List every unique of the chosen class instead of the bases", Array.Empty<object>())
		};
		AutomationProperties.SetName((DependencyObject)(object)checkBox, (string)checkBox.ToolTip);
		checkBox.Checked += UniquesSwitchChanged;
		checkBox.Unchecked += UniquesSwitchChanged;
		ClassButtons.Children.Add(checkBox);
	}

	private void ClassClicked(object sender, RoutedEventArgs e)
	{
		string text = (string)((FrameworkElement)sender).Tag;
		if (text == "skillgems")
		{
			GemsClicked(sender, e);
			return;
		}
		_class = ((text.Length == 0) ? null : text);
		if (_class != null)
		{
			_gemsMode = false;
		}
		else if (_gemsMode && text.Length == 0)
		{
			_gemsMode = false;
		}
		foreach (var (text3, toggleButton2) in _classButtons)
		{
			toggleButton2.IsChecked = ((text3 == "skillgems") ? _gemsMode : (text3 == (_class ?? "")));
		}
		ShowBases();
	}

	private void GemsClicked(object sender, RoutedEventArgs e)
	{
		if (_updating)
		{
			return;
		}
		_gemsMode = ((ToggleButton)sender).IsChecked == true;
		if (_gemsMode)
		{
			_uniquesMode = false;
			_class = null;
		}
		foreach (var (text2, toggleButton2) in _classButtons)
		{
			toggleButton2.IsChecked = ((text2 == "skillgems") ? _gemsMode : (!_gemsMode && text2 == (_class ?? "")));
		}
		ShowBases();
	}

	private void UniquesSwitchChanged(object sender, RoutedEventArgs e)
	{
		if (_updating)
		{
			return;
		}
		_uniquesMode = ((ToggleButton)sender).IsChecked == true;
		if (_uniquesMode)
		{
			_gemsMode = false;
			_class = null;
		}
		foreach (var (text2, toggleButton2) in _classButtons)
		{
			if (text2 == "skillgems")
			{
				toggleButton2.IsChecked = false;
				toggleButton2.IsEnabled = !_uniquesMode;
			}
			else
			{
				toggleButton2.IsChecked = text2 == (_class ?? "");
			}
		}
		ShowBases();
	}

	private void BaseSearchChanged(object sender, TextChangedEventArgs e)
	{
		ShowBases();
	}

	private void ShowBases()
	{
		//IL_04a2: Unknown result type (might be due to invalid IL or missing references)
		if (_catalog == null)
		{
			return;
		}
		string search = BaseSearch.Text.Trim();
		List<BaseRow> list = new List<BaseRow>();
		if (_gemsMode)
		{
			foreach (CraftGem gem in _catalog.Gems)
			{
				if (string.IsNullOrWhiteSpace(gem.Zh) || string.Equals(gem.Zh, gem.Name, StringComparison.Ordinal))
				{
					continue;
				}
				string zh = gem.Zh;
				string[] obj = new string[4]
				{
					gem.Support ? L.Text("Support", Array.Empty<object>()) : L.Text("Active", Array.Empty<object>()),
					gem.Awakened ? L.Text("Awakened", Array.Empty<object>()) : (gem.Exceptional ? L.Text("Exceptional", Array.Empty<object>()) : ""),
					(gem.MaxLevel > 0) ? L.Text("max level {0}", new object[1] { gem.MaxLevel }) : "",
					null
				};
				string zh2 = gem.Zh;
				obj[3] = ((zh2 != null && zh2.Length > 0) ? gem.Name : "");
				string detail = string.Join(" · ", obj.Where((string s) => s.Length > 0));
				if (search.Length <= 0 || Matches(zh, search) || Matches(gem.Name, search) || Matches(gem.Id, search))
				{
					CraftBase craftBase = _catalog.Bases.FirstOrDefault((CraftBase b) => b.Id == gem.Id);
					list.Add(new BaseRow(craftBase ?? new CraftBase(gem.Id, gem.Name, gem.Class, 1, 1, 0, new List<int>(new int[3]), 0, Quality: false, Array.Empty<string>(), new Dictionary<string, int>(), Array.Empty<CraftEnchant>()), (PackIconKind)(gem.Support ? 4316 : 2415), zh, detail)
					{
						Gem = gem
					});
					if (list.Count > 2000)
					{
						break;
					}
				}
			}
		}
		else if (_uniquesMode)
		{
			foreach (CraftUnique u in _catalog.Uniques)
			{
				CraftBase craftBase2 = _catalog.Bases.FirstOrDefault((CraftBase b) => b.Id == u.Base);
				if ((object)craftBase2 == null || (_class != null && craftBase2.Class != _class))
				{
					continue;
				}
				string zh3 = u.Zh;
				string text = ((zh3 != null && zh3.Length > 0) ? zh3 : u.Name);
				string text2 = BaseName(craftBase2) + " · " + L.Text("level {0}", new object[1] { u.Level });
				string zh2 = u.Zh;
				if (zh2 != null && zh2.Length > 0)
				{
					text2 = text2 + " · " + u.Name;
				}
				if (u.Variants.Count > 0)
				{
					text2 = text2 + " · " + L.Text("{0} variants", new object[1] { u.Variants.Count });
				}
				if (search.Length <= 0 || Matches(text, search) || Matches(u.Name, search) || Matches(text2, search) || Matches(u.Base, search))
				{
					list.Add(new BaseRow(craftBase2, IconOf(craftBase2.Class), text, text2)
					{
						Unique = u
					});
					if (list.Count > 1500)
					{
						break;
					}
				}
			}
			list = list.OrderBy(delegate(BaseRow r)
			{
				int num = Array.IndexOf(ClassOrder, r.Base.Class);
				return (num < 0) ? 100 : num;
			}).ThenBy<BaseRow, string>((BaseRow r) => r.Base.Class, StringComparer.Ordinal).ThenBy((BaseRow r) => r.Base.DropLevel)
				.ThenBy<BaseRow, string>((BaseRow r) => r.Name, StringComparer.Create(L.Current.Culture, ignoreCase: true))
				.ToList();
		}
		else
		{
			list = (from b in _catalog.Bases
				where _class == null || b.Class == _class
				select (Base: b, Name: BaseName(b)) into row
				where search.Length == 0 || Matches(row.Name, search) || Matches(row.Base.Name, search) || Matches(row.Base.Id, search)
				select row).OrderBy<(CraftBase, string), int>(delegate((CraftBase Base, string Name) row)
			{
				int num = Array.IndexOf(ClassOrder, row.Base.Class);
				return (num < 0) ? 100 : num;
			}).ThenBy<(CraftBase, string), string>(((CraftBase Base, string Name) row) => row.Base.Class, StringComparer.Ordinal).ThenBy<(CraftBase, string), int>(((CraftBase Base, string Name) row) => row.Base.DropLevel)
				.ThenBy<(CraftBase, string), string>(((CraftBase Base, string Name) row) => row.Name, StringComparer.Create(L.Current.Culture, ignoreCase: true))
				.Select<(CraftBase, string), BaseRow>(delegate((CraftBase Base, string Name) row)
				{
					//IL_0011: Unknown result type (might be due to invalid IL or missing references)
					return new BaseRow(row.Base, IconOf(row.Base.Class), row.Name, BaseDetail(row.Base));
				})
				.ToList();
		}
		_updating = true;
		BaseList.ItemsSource = list;
		BaseList.SelectedItem = list.FirstOrDefault((BaseRow r) => r.Base == _base);
		_updating = false;
	}

	private string BaseDetail(CraftBase b)
	{
		List<string> list = new List<string>();
		list.Add(ClassName(b.Class));
		list.Add(L.Text("level {0}", new object[1] { b.DropLevel }));
		List<string> list2 = list;
		string[] names = new string[3]
		{
			L.Text("Str", Array.Empty<object>()),
			L.Text("Dex", Array.Empty<object>()),
			L.Text("Int", Array.Empty<object>())
		};
		List<string> list3 = b.Requirements.Select((int r, int i) => (r > 0) ? $"{names[i]} {r}" : null).OfType<string>().ToList();
		if (list3.Count > 0)
		{
			list2.Add(string.Join(" ", list3));
		}
		return string.Join(" · ", list2);
	}

	private void BaseChosen(object sender, SelectionChangedEventArgs e)
	{
		if (_updating || !(BaseList.SelectedItem is BaseRow baseRow) || baseRow.Base == _base)
		{
			return;
		}
		CraftUnique unique = baseRow.Unique;
		if ((object)unique != null)
		{
			StartUnique(unique);
			_updating = true;
			BaseList.SelectedItem = null;
			_updating = false;
			return;
		}
		CraftGem gem = baseRow.Gem;
		if ((object)gem != null)
		{
			StartGem(gem);
			_updating = true;
			BaseList.SelectedItem = null;
			_updating = false;
		}
		else
		{
			SetBase(baseRow.Base);
		}
	}

	private void SetBase(CraftBase b)
	{
		if (_catalog == null)
		{
			return;
		}
		List<CraftedMod> start = _catalog.NewMods(b);
		List<CraftedMod> list = _item.Mods.Where((CraftedMod m) => m.Section == "explicit" && b.Pools.Keys.Any((string k) => _catalog.Pool(b, k, start).Any((CraftMod p) => p.Id == m.Id))).ToList();
		_base = b;
		_item.Base = b.Id;
		CraftedItem item = _item;
		List<CraftedMod> list2 = start;
		List<CraftedMod> list3 = list;
		int num = list2.Count + list3.Count;
		List<CraftedMod> list4 = new List<CraftedMod>(num);
		CollectionsMarshal.SetCount(list4, num);
		Span<CraftedMod> span = CollectionsMarshal.AsSpan(list4);
		int num2 = 0;
		Span<CraftedMod> span2 = CollectionsMarshal.AsSpan(list2);
		span2.CopyTo(span.Slice(num2, span2.Length));
		num2 += span2.Length;
		Span<CraftedMod> span3 = CollectionsMarshal.AsSpan(list3);
		span3.CopyTo(span.Slice(num2, span3.Length));
		num2 += span3.Length;
		item.Mods = list4;
		if (!b.Quality)
		{
			_item.Quality = 0;
		}
		if (b.Sockets == 0)
		{
			_item.Sockets = null;
		}
		ShowItem();
		ShowModKinds();
	}

	private CraftedMod NewMod(CraftMod mod, string section)
	{
		return CrafterCatalog.NewMod(_base, mod, section);
	}

	private bool ExtPoolFits(CraftPoolInfo pool)
	{
		if (!(pool.Key == "unique"))
		{
			if ((object)_base != null)
			{
				return pool.ByClass.ContainsKey(_base.Class);
			}
			return false;
		}
		return true;
	}

	private IEnumerable<CraftMod> InfluenceMods(ModKindChoice kind)
	{
		if (_catalog == null || (object)_base == null || !Influences.Contains(kind.Pool))
		{
			yield break;
		}
		string label = L.Text(StateName(kind.Pool), Array.Empty<object>());
		foreach (CraftMod value in _catalog.Mods.Values)
		{
			if (value.Tags.Contains("influence_mod"))
			{
				string text = _display?.ModName(value) ?? value.Name;
				if (text.Length != 0 && text.Contains(label, StringComparison.Ordinal))
				{
					yield return value;
				}
			}
		}
	}

	private IEnumerable<CraftMod> WithFamilySiblings(IReadOnlyList<CraftMod> listed)
	{
		HashSet<string> seen = new HashSet<string>(listed.Select((CraftMod m) => m.Id), StringComparer.Ordinal);
		HashSet<int> families = new HashSet<int>(listed.SelectMany((CraftMod m) => m.Families));
		foreach (CraftMod mod in _catalog.Mods.Values)
		{
			if (!seen.Contains(mod.Id) && mod.Families.Any(families.Contains))
			{
				CraftMod craftMod = listed.FirstOrDefault((CraftMod m) => m.Families.Any(((IEnumerable<int>)mod.Families).Contains<int>));
				if ((object)craftMod != null && mod.Generation == craftMod.Generation && mod.Domain == craftMod.Domain && mod.Tags.OrderBy<string, string>((string t) => t, StringComparer.Ordinal).SequenceEqual(craftMod.Tags.OrderBy<string, string>((string t) => t, StringComparer.Ordinal)))
				{
					seen.Add(mod.Id);
					yield return mod;
				}
			}
		}
	}

	private void ShowModKinds()
	{
		if (_catalog == null)
		{
			return;
		}
		ModKindChoice modKindChoice = ModKind.SelectedItem as ModKindChoice;
		List<ModKindChoice> kinds = new List<ModKindChoice>();
		Group(L.Text("Enchantments", Array.Empty<object>()));
		foreach (ModKindChoice item in ExtKinds("enchant", "labyrinth", "heistenchant"))
		{
			kinds.Add(item);
		}
		CraftBase craftBase = _base;
		if ((object)craftBase != null && _catalog.Anoints.TryGetValue(craftBase.Class, out IReadOnlyList<CraftAnoint> value) && value.Count > 0)
		{
			kinds.Add(new ModKindChoice(L.Text("Anointments", Array.Empty<object>()), "anoint", "enchant", (CraftMod _) => true));
		}
		CraftBase? craftBase2 = _base;
		if ((object)craftBase2 != null && craftBase2.Enchants.Count > 0)
		{
			kinds.Add(new ModKindChoice(L.Text("Enchantments", Array.Empty<object>()), "enchants", "enchant", (CraftMod _) => true));
		}
		kinds.Add(new ModKindChoice(L.Text("Enchantments (no rules)", Array.Empty<object>()), "any:enchant,labyrinth,heistenchant", "enchant", (CraftMod _) => true));
		Group(L.Text("Scourge", Array.Empty<object>()));
		foreach (ModKindChoice item2 in ExtKinds("scourgeup", "scourgedown"))
		{
			kinds.Add(item2);
		}
		Group(L.Text("Base affixes", Array.Empty<object>()));
		if ((object)_base != null && _base.Pools.ContainsKey("corrupted"))
		{
			kinds.Add(new ModKindChoice(L.Text("Corruption implicits", Array.Empty<object>()), "corrupted", "implicit", (CraftMod _) => true));
		}
		foreach (ModKindChoice item3 in ExtKinds("corrupted", "synthesis", "synthesis_corrupted"))
		{
			kinds.Add(item3);
		}
		string[] array = new string[2] { "searing", "eater" };
		foreach (string text in array)
		{
			if (_catalog.ModPools.TryGetValue(text, out CraftPoolInfo value2) && ExtPoolFits(value2))
			{
				kinds.Add(new ModKindChoice(value2.Title, "ext:" + text, "implicit", (CraftMod _) => true));
				kinds.Add(new ModKindChoice(L.Text("{0} Spread", new object[1] { value2.Title }), "ext:" + text, "implicit", (CraftMod _) => true));
			}
		}
		kinds.Add(new ModKindChoice(L.Text("Base affixes (no rules)", Array.Empty<object>()), "any:corrupted,synthesis,synthesis_corrupted,searing,eater,graft_corrupted,corruption_upgrade", "implicit", (CraftMod _) => true));
		Group(L.Text("Regular modifiers", Array.Empty<object>()));
		kinds.Add(new ModKindChoice(L.Text("Regular modifiers", Array.Empty<object>()), "affix", "explicit", (CraftMod _) => true));
		Group(L.Text("Uniques", Array.Empty<object>()));
		if (_catalog.ModPools.TryGetValue("unique", out CraftPoolInfo value3))
		{
			kinds.Add(new ModKindChoice(value3.Title, "ext:unique", "implicit", (CraftMod _) => true));
		}
		kinds.Add(new ModKindChoice(L.Text("Any modifier (no rules)", Array.Empty<object>()), "", "explicit", (CraftMod _) => true));
		ModKind.ItemsSource = kinds;
		MarkKindHeaders();
		ComboBox modKind = ModKind;
		ModKindChoice selectedItem;
		if ((object)modKindChoice != null)
		{
			ModKindChoice modKindChoice2 = modKindChoice;
			if (kinds.Contains(modKindChoice2))
			{
				selectedItem = modKindChoice2;
				goto IL_05d5;
			}
		}
		bool flag = (((object)modKindChoice == null || !modKindChoice.IsHeader) ? true : false);
		selectedItem = (flag ? kinds.FirstOrDefault((ModKindChoice k) => !k.IsHeader) : _lastKind);
		goto IL_05d5;
		IL_05d5:
		modKind.SelectedItem = selectedItem;
		_lastKind = ModKind.SelectedItem as ModKindChoice;
		ShowAffixRow();
		ShowMods();
		void Group(string title)
		{
			kinds.Add(new ModKindChoice(title, "", "", (CraftMod _) => false)
			{
				IsHeader = true
			});
		}
	}

	private void MarkKindHeaders()
	{
		if (_kindHeaders == null)
		{
			_kindHeaders = ModKind.ItemContainerGenerator;
			_kindHeaders.StatusChanged += delegate
			{
				if (_kindHeaders.Status == GeneratorStatus.ContainersGenerated)
				{
					MarkAll();
				}
			};
		}
		if (ModKind.ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated)
		{
			MarkAll();
		}
		void MarkAll()
		{
			foreach (object item in ModKind.ItemContainerGenerator.Items)
			{
				if (item is ModKindChoice { IsHeader: not false } && ModKind.ItemContainerGenerator.ContainerFromItem(item) is ComboBoxItem comboBoxItem)
				{
					comboBoxItem.Focusable = false;
					comboBoxItem.IsEnabled = false;
					comboBoxItem.Opacity = 1.0;
					comboBoxItem.Cursor = Cursors.Arrow;
				}
			}
		}
	}

	private IEnumerable<ModKindChoice> ExtKinds(params string[] keys)
	{
		CrafterCatalog catalog = _catalog ?? throw new InvalidOperationException("the catalog is not loaded");
		foreach (string text in keys)
		{
			if (catalog.ModPools.TryGetValue(text, out CraftPoolInfo value) && ExtPoolFits(value))
			{
				yield return new ModKindChoice(value.Title, "ext:" + text, SectionOfPool(text), (CraftMod _) => true);
			}
		}
	}

	private void ShowAffixRow()
	{
		bool flag = (ModKind.SelectedItem as ModKindChoice)?.Pool == "affix" && (object)_base != null;
		if (_affixRow != null)
		{
			_affixRow.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		}
		if (!flag || (object)_base == null)
		{
			return;
		}
		ToggleButton? affixPrefixButton = _affixPrefixButton;
		bool flag2 = affixPrefixButton == null || affixPrefixButton.IsChecked != false;
		List<AffixSourceChoice> list = new List<AffixSourceChoice>
		{
			new AffixSourceChoice(L.Text("Normal", Array.Empty<object>()), "pool")
		};
		string[] influences = Influences;
		foreach (string text in influences)
		{
			if (_base.Pools.ContainsKey(text))
			{
				list.Add(new AffixSourceChoice(L.Text(StateName(text), Array.Empty<object>()), text));
			}
		}
		influences = AffixExtPools;
		foreach (string text2 in influences)
		{
			CrafterCatalog? catalog = _catalog;
			if (catalog != null && catalog.ModPools.TryGetValue(text2, out CraftPoolInfo value) && ExtPoolFits(value))
			{
				list.Add(new AffixSourceChoice(value.Title, "ext:" + text2));
			}
		}
		ToggleButton? affixPrefixButton2 = _affixPrefixButton;
		bool flag3 = affixPrefixButton2 == null || affixPrefixButton2.IsChecked != false;
		list.Add(new AffixSourceChoice(L.Text(flag3 ? "Prefix (no rules)" : "Suffix (no rules)", Array.Empty<object>()), flag3 ? "__anyp" : "__anys"));
		string current = (_affixSource?.SelectedItem as AffixSourceChoice)?.Pool ?? "pool";
		_affixSource.ItemsSource = list;
		_affixSource.SelectedItem = list.FirstOrDefault((AffixSourceChoice s) => s.Pool == current) ?? list[0];
		if (_affixPrefixButton != null)
		{
			_affixPrefixButton.IsChecked = flag2;
		}
		if (_affixSuffixButton != null)
		{
			_affixSuffixButton.IsChecked = !flag2;
		}
	}

	private void EnsureAffixRow()
	{
		if (_affixRow != null)
		{
			return;
		}
		_affixPrefixButton = new ToggleButton
		{
			Style = (Style)FindResource("Crafter.Chip"),
			Content = L.Text("Prefix", Array.Empty<object>()),
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
		};
		_affixSuffixButton = new ToggleButton
		{
			Style = (Style)FindResource("Crafter.Chip"),
			Content = L.Text("Suffix", Array.Empty<object>()),
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};
		_affixSource = new ComboBox
		{
			MinWidth = 150.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
		};
		_affixPrefixButton.Checked += delegate
		{
			_affixSuffixButton.IsChecked = false;
			ShowAffixRow();
			ShowMods();
		};
		_affixPrefixButton.Unchecked += delegate
		{
			if (_affixSuffixButton.IsChecked != true)
			{
				_affixPrefixButton.IsChecked = true;
			}
		};
		_affixSuffixButton.Checked += delegate
		{
			_affixPrefixButton.IsChecked = false;
			ShowAffixRow();
			ShowMods();
		};
		_affixSuffixButton.Unchecked += delegate
		{
			if (_affixPrefixButton.IsChecked != true)
			{
				_affixSuffixButton.IsChecked = true;
			}
		};
		_affixSource.SelectionChanged += delegate
		{
			ShowMods();
		};
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
			Visibility = Visibility.Collapsed
		};
		DockPanel.SetDock(dockPanel, Dock.Top);
		dockPanel.Children.Add(_affixPrefixButton);
		dockPanel.Children.Add(_affixSuffixButton);
		dockPanel.Children.Add(_affixSource);
		_affixRow = dockPanel;
		int num = ModsView.Children.IndexOf(ModSearch);
		ModsView.Children.Insert((num < 0) ? 1 : num, dockPanel);
	}

	internal static string SectionOfPool(string pool)
	{
		switch (pool)
		{
		case "scourgeup":
		case "scourgedown":
			return "scourge";
		case "labyrinth":
			return "enchant";
		case "enchant":
		case "heistenchant":
			return "enchant";
		case "weapontree":
			return "scourge";
		case "corrupted":
		case "synthesis":
		case "unique":
		case "synthesis_corrupted":
		case "graft_corrupted":
		case "corruption_upgrade":
			return "implicit";
		default:
			return "explicit";
		}
	}

	private IEnumerable<CraftMod> AnyMods(string keys)
	{
		return (from id in keys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).SelectMany((string key) => _catalog?.ModPools.GetValueOrDefault(key)?.ByClass.Values.SelectMany((IReadOnlyList<string> v) => v) ?? Array.Empty<string>()).Distinct<string>(StringComparer.Ordinal)
			select _catalog.Mods.GetValueOrDefault(id)).OfType<CraftMod>();
	}

	private IEnumerable<CraftMod> ExtMods(string poolKey)
	{
		if (_catalog != null && (object)_base != null)
		{
			CraftPoolInfo valueOrDefault = _catalog.ModPools.GetValueOrDefault(poolKey);
			if ((object)valueOrDefault != null)
			{
				IEnumerable<string> source;
				if (!(valueOrDefault.Key == "unique"))
				{
					IReadOnlyList<string> readOnlyList2;
					if (!valueOrDefault.ByClass.TryGetValue(_base.Class, out IReadOnlyList<string> value))
					{
						IReadOnlyList<string> readOnlyList = Array.Empty<string>();
						readOnlyList2 = readOnlyList;
					}
					else
					{
						readOnlyList2 = value;
					}
					IEnumerable<string> enumerable = readOnlyList2;
					source = enumerable;
				}
				else
				{
					source = valueOrDefault.ByClass.Values.SelectMany((IReadOnlyList<string> v) => v).Distinct();
				}
				return source.Select((string id) => _catalog.Mods.GetValueOrDefault(id)).OfType<CraftMod>();
			}
		}
		return Array.Empty<CraftMod>();
	}

	private void ModFilterChanged(object sender, RoutedEventArgs e)
	{
		if (_updating)
		{
			return;
		}
		if (ModKind.SelectedItem is ModKindChoice { IsHeader: not false })
		{
			_updating = true;
			try
			{
				ModKind.SelectedItem = _lastKind;
			}
			finally
			{
				_updating = false;
			}
			if (ModKind.SelectedItem == null)
			{
				ModKind.SelectedIndex = 0;
			}
		}
		else
		{
			_lastKind = ModKind.SelectedItem as ModKindChoice;
			ShowAffixRow();
			ShowMods();
		}
	}

	private void ShowMods()
	{
		if (_catalog == null || ModList == null || ModsView.Visibility != Visibility.Visible)
		{
			return;
		}
		if ((object)_base == null)
		{
			ModList.ItemsSource = null;
			ModHint.Text = L.Text("Choose a base first: what can roll depends on it.", Array.Empty<object>());
			return;
		}
		ModKindChoice modKindChoice = ModKind.SelectedItem as ModKindChoice;
		if ((object)modKindChoice == null)
		{
			return;
		}
		if (modKindChoice.Pool == "affix")
		{
			string pool = (_affixSource?.SelectedItem as AffixSourceChoice)?.Pool ?? "pool";
			ToggleButton? affixPrefixButton = _affixPrefixButton;
			bool prefix = affixPrefixButton == null || affixPrefixButton.IsChecked != false;
			modKindChoice = modKindChoice with
			{
				Pool = pool,
				Filter = (CraftMod m) => (!prefix) ? m.Suffix : m.Prefix
			};
		}
		_currentPool = modKindChoice.Pool;
		string search = ModSearch.Text.Trim();
		int level = _item.ItemLevel;
		if (modKindChoice.Pool == "anoint")
		{
			List<ModRow> list = new List<ModRow>();
			CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault("GrantedPassive");
			foreach (CraftAnoint item3 in _catalog.Anoints.GetValueOrDefault(_base.Class) ?? Array.Empty<CraftAnoint>())
			{
				string oilText = item3.OilText;
				string mod = item3.Mod;
				CraftMod craftMod;
				string text;
				if (mod != null && mod.Length > 0)
				{
					CraftMod valueOrDefault2 = _catalog.Mods.GetValueOrDefault(mod);
					if ((object)valueOrDefault2 != null)
					{
						craftMod = valueOrDefault2;
						IReadOnlyList<string> readOnlyList = _display.Lines(craftMod);
						text = ((readOnlyList.Count > 0) ? string.Join("\n", readOnlyList) : mod);
						goto IL_025e;
					}
				}
				craftMod = valueOrDefault ?? new CraftMod("GrantedPassive", "", 3, 1, 1, Array.Empty<int>(), Array.Empty<string>(), Array.Empty<CraftStat>());
				text = L.Text("Allocates {0}", new object[1] { item3.Name });
				goto IL_025e;
				IL_025e:
				if (search.Length <= 0 || Matches(text, search) || Matches(item3.Name, search) || Matches(item3.En, search) || Matches(oilText, search) || Matches(craftMod.Id, search))
				{
					list.Add(new ModRow(craftMod, -1, "enchant", "·", "", text, oilText, 1.0)
					{
						Anoint = item3
					});
					if (list.Count > 8000)
					{
						break;
					}
				}
			}
			ModList.ItemsSource = list;
			ModHint.Text = ((list.Count == 0) ? L.Text("Nothing matches.", Array.Empty<object>()) : "");
			return;
		}
		IEnumerable<(CraftMod m, int)> source;
		if (modKindChoice.Pool.Length != 0)
		{
			if (!(modKindChoice.Pool == "__anyp"))
			{
				if (!(modKindChoice.Pool == "__anys"))
				{
					if (!modKindChoice.Pool.StartsWith("any:", StringComparison.Ordinal))
					{
						if (!(modKindChoice.Pool == "enchants"))
						{
							if (!modKindChoice.Pool.StartsWith("ext:", StringComparison.Ordinal))
							{
								int pool2 = _catalog.PoolId(_base, modKindChoice.Pool, _item.Mods);
								if (!_catalog.Pools.TryGetValue(pool2, out IReadOnlyList<CraftMod> value) || value.Count <= 0)
								{
									source = from m in InfluenceMods(modKindChoice).Where(modKindChoice.Filter)
										select (Mod: m, Pool: -1);
								}
								else
								{
									IEnumerable<(CraftMod, int)> enumerable = from m in WithFamilySiblings(value).Where(modKindChoice.Filter)
										select (m: m, pool: pool2);
									source = enumerable;
								}
							}
							else
							{
								source = from m in ExtMods(modKindChoice.Pool.Substring(4))
									select (Mod: m, Pool: -1);
							}
						}
						else
						{
							source = from m in _base.Enchants.Select((CraftEnchant e) => _catalog.Mods.GetValueOrDefault(e.Id)).OfType<CraftMod>()
								select (Mod: m, Pool: -1);
						}
					}
					else
					{
						source = from m in AnyMods(modKindChoice.Pool.Substring(4))
							select (Mod: m, Pool: -1);
					}
				}
				else
				{
					source = from m in _catalog.Mods.Values
						where m.Suffix
						select (Mod: m, Pool: -1);
				}
			}
			else
			{
				source = from m in _catalog.Mods.Values
					where m.Prefix
					select (Mod: m, Pool: -1);
			}
		}
		else
		{
			source = from m in _catalog.Mods.Values.Where(modKindChoice.Filter)
				select (Mod: m, Pool: -1);
		}
		List<ModRow> list2 = new List<ModRow>();
		foreach (IGrouping<string, (CraftMod Mod, int Pool)> item4 in from p in source
			group p by p.m.Group)
		{
			List<(CraftMod, int)> list3 = item4.OrderByDescending<(CraftMod, int), int>(((CraftMod Mod, int Pool) p) => p.Mod.Level).ToList();
			foreach (var item5 in (BestTiers.IsChecked == true) ? list3.Where<(CraftMod, int)>(((CraftMod Mod, int Pool) p) => AnyLevel.IsChecked == true || p.Mod.Level <= level).Take(1) : list3.Where<(CraftMod, int)>(((CraftMod Mod, int Pool) p) => AnyLevel.IsChecked == true || p.Mod.Level <= level))
			{
				CraftMod item = item5.Item1;
				int item2 = item5.Item2;
				List<int> values = ((modKindChoice.Pool == "enchants") ? NewMod(item, modKindChoice.Section).Values : null);
				IReadOnlyList<string> readOnlyList2 = _display.Lines(item, values);
				string text2 = _display.ModName(item);
				string text3 = ((readOnlyList2.Count > 0) ? string.Join("\n", readOnlyList2) : (item.Id + " (" + string.Join(", ", item.Stats.Select((CraftStat s) => s.Id)) + ")"));
				if (search.Length <= 0 || Matches(text3, search) || Matches(item.Id, search) || Matches(text2, search) || Matches(item.Name, search) || item.Tags.Any((string t) => Matches(t, search)) || (_display.HasDescriptions && _catalog.Lines(item, values).Any((string line) => Matches(line, search))))
				{
					int num = ((item2 >= 0) ? _catalog.Tier(item2, item) : 0);
					string detail = string.Join(" · ", new string[3]
					{
						text2,
						L.Text("item level {0}", new object[1] { item.Level }),
						item.Id
					}.Where((string s) => s.Length > 0));
					list2.Add(new ModRow(item, item2, modKindChoice.Section, (num > 0) ? $"T{num}" : "·", (num > 0) ? L.Text("Tier {0} of {1}", new object[2] { num, list3.Count }) : "", text3, detail, (item.Level <= level) ? 1.0 : 0.5));
				}
			}
			if (list2.Count > 8000)
			{
				break;
			}
		}
		ModList.ItemsSource = list2;
		ModHint.Text = ((list2.Count == 0) ? L.Text("Nothing matches.", Array.Empty<object>()) : L.Text("{0} shown. The best tier for the item level comes first in each group.", new object[1] { list2.Count }));
	}

	private void AddModClicked(object sender, RoutedEventArgs e)
	{
		if (((FrameworkElement)sender).Tag is ModRow row)
		{
			AddMod(row);
		}
	}

	private void ModListDoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (ModList.SelectedItem is ModRow row && !(e.OriginalSource is Button))
		{
			AddMod(row);
		}
	}

	private void ModListKeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Invalid comparison between Unknown and I4
		if ((int)e.Key == 6 && ModList.SelectedItem is ModRow row)
		{
			AddMod(row);
			e.Handled = true;
		}
	}

	private bool HasEldritch(int generation)
	{
		if (_catalog != null)
		{
			return _item.Mods.Any(delegate(CraftedMod m)
			{
				CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault(m.Id);
				if ((object)valueOrDefault != null)
				{
					int generation2 = valueOrDefault.Generation;
					return generation2 == generation;
				}
				return false;
			});
		}
		return false;
	}

	private void AddMod(ModRow row)
	{
		List<CraftedMod> mods = _item.Mods;
		CraftAnoint anoint = row.Anoint;
		object obj;
		if ((object)anoint == null)
		{
			obj = NewMod(row.Mod, row.Section);
		}
		else
		{
			string mod = anoint.Mod;
			if (mod == null || mod.Length <= 0 || (object)_catalog?.Mods.GetValueOrDefault(mod) == null)
			{
				obj = new CraftedMod
				{
					Id = "GrantedPassive",
					Section = "enchant"
				};
				object obj2 = obj;
				int num = 1;
				List<int> list = new List<int>(num);
				CollectionsMarshal.SetCount(list, num);
				CollectionsMarshal.AsSpan(list)[0] = anoint.GraphId;
				((CraftedMod)obj2).Values = list;
			}
			else
			{
				obj = NewMod(_catalog.Mods[mod], "enchant");
			}
		}
		mods.Add((CraftedMod)obj);
		if (_currentPool.Length > 0)
		{
			string text = (_currentPool.StartsWith("ext:", StringComparison.Ordinal) ? _currentPool.Substring(4) : _currentPool);
			if (Influences.Contains(text) && !_item.States.Contains(text))
			{
				_item.States.Add(text);
				if (_stateButtons.TryGetValue(text, out ToggleButton value))
				{
					_updating = true;
					value.IsChecked = true;
					_updating = false;
				}
				ShowItem();
				Status(L.Text("Added {0} · {1} on", new object[2]
				{
					row.Text.Replace('\n', ' '),
					StateName(text)
				}));
				return;
			}
			if ((text == "searing" || text == "eater") ? true : false)
			{
				CrafterCatalog? catalog = _catalog;
				object obj3;
				if (catalog == null)
				{
					obj3 = null;
				}
				else
				{
					IReadOnlyDictionary<string, CraftMod> mods2 = catalog.Mods;
					List<CraftedMod> mods3 = _item.Mods;
					obj3 = mods2.GetValueOrDefault(mods3[mods3.Count - 1].Id);
				}
				CraftMod craftMod = (CraftMod)obj3;
				if ((object)craftMod != null)
				{
					int generation = craftMod.Generation;
					if (generation == ((text == "searing") ? 28 : 29))
					{
						_item.States.RemoveAll((string s) => (s == "searing" || s == "eater") ? true : false);
						_item.States.Add(text);
					}
				}
			}
		}
		ShowItem();
		Status(L.Text("Added {0}", new object[1] { row.Text.Replace('\n', ' ') }));
	}

	private void RarityChosen(object sender, RoutedEventArgs e)
	{
		if (!_updating)
		{
			_item.Rarity = (string)((FrameworkElement)sender).Tag;
			ShowItem();
		}
	}

	private void StateClicked(object sender, RoutedEventArgs e)
	{
		if (_updating)
		{
			return;
		}
		ToggleButton toggleButton = (ToggleButton)sender;
		string text = (string)toggleButton.Tag;
		if ((text == "searing" || text == "eater") ? true : false)
		{
			bool valueOrDefault = toggleButton.IsChecked == true;
			string text2 = ((text == "searing") ? "eater" : "searing");
			if (valueOrDefault)
			{
				SetEldritch(text);
			}
			else
			{
				ClearEldritch(text);
			}
			_updating = true;
			try
			{
				if (_stateButtons.TryGetValue(text, out ToggleButton value))
				{
					value.IsChecked = valueOrDefault;
				}
				if (_stateButtons.TryGetValue(text2, out ToggleButton value2))
				{
					value2.IsChecked = false;
				}
				if (valueOrDefault)
				{
					_item.States.Remove(text2);
					if (!_item.States.Contains(text))
					{
						_item.States.Add(text);
					}
				}
				else
				{
					_item.States.Remove(text);
				}
			}
			finally
			{
				_updating = false;
			}
			ShowItem();
			return;
		}
		if (toggleButton.IsChecked == true)
		{
			if (!_item.States.Contains(text))
			{
				_item.States.Add(text);
			}
		}
		else
		{
			_item.States.Remove(text);
		}
		if (Influences.Contains(text))
		{
			ShowModKinds();
		}
		ShowItem();
	}

	private void SetEldritch(string family)
	{
		if ((object)_base != null && _catalog != null)
		{
			string key = ((family == "searing") ? "searing" : "eater");
			CraftMod craftMod = (_catalog.ModPools.GetValueOrDefault(key)?.ByClass.GetValueOrDefault(_base.Class) ?? Array.Empty<string>()).Select((string id) => _catalog.Mods.GetValueOrDefault(id)).OfType<CraftMod>().FirstOrDefault((CraftMod m) => m.Generation == ((family == "searing") ? 28 : 29) && !m.Id.Contains("Presence", StringComparison.Ordinal));
			if ((object)craftMod != null)
			{
				ClearEldritch("searing");
				ClearEldritch("eater");
				_item.Mods.Insert(0, NewMod(craftMod, "implicit"));
			}
		}
	}

	private void ClearEldritch(string family)
	{
		if (_catalog == null)
		{
			return;
		}
		int gen = ((family == "searing") ? 28 : 29);
		_item.Mods.RemoveAll(delegate(CraftedMod m)
		{
			CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault(m.Id);
			bool flag;
			if ((object)valueOrDefault != null)
			{
				int generation = valueOrDefault.Generation;
				if ((uint)(generation - 28) <= 1u)
				{
					flag = true;
					goto IL_0033;
				}
			}
			flag = false;
			goto IL_0033;
			IL_0033:
			if (flag)
			{
				return valueOrDefault.Generation == gen;
			}
			return false;
		});
	}

	private void RelicChanged(object sender, RoutedEventArgs e)
	{
		if (!_updating)
		{
			_item.Relic = ((ToggleButton)sender).IsChecked == true;
			ShowPreview();
		}
	}

	private void LevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_updating)
		{
			_item.ItemLevel = (int)LevelSlider.Value;
			LevelBox.Text = _item.ItemLevel.ToString();
			ShowPreview();
			ShowMods();
		}
	}

	private void QualityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_updating)
		{
			_item.Quality = (int)QualitySlider.Value;
			QualityBox.Text = _item.Quality.ToString();
			ShowPreview();
		}
	}

	private void LevelTyped(object sender, RoutedEventArgs e)
	{
		if (int.TryParse(LevelBox.Text, out var result))
		{
			LevelSlider.Value = Math.Clamp(result, 1, 100);
		}
		LevelBox.Text = ((int)LevelSlider.Value).ToString();
	}

	private void QualityTyped(object sender, RoutedEventArgs e)
	{
		if (int.TryParse(QualityBox.Text, out var result))
		{
			QualitySlider.Value = Math.Clamp(result, 0, 30);
		}
		QualityBox.Text = ((int)QualitySlider.Value).ToString();
	}

	private void NumberKeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Invalid comparison between Unknown and I4
		if ((int)e.Key == 6)
		{
			if (sender == LevelBox)
			{
				LevelTyped(sender, e);
			}
			else
			{
				QualityTyped(sender, e);
			}
			e.Handled = true;
		}
	}

	private void SocketsChanged(object sender, TextChangedEventArgs e)
	{
		if (!_updating)
		{
			string text = SocketBox.Text.Trim();
			_item.Sockets = ((text.Length == 0) ? null : text);
			ShowSockets();
			ShowPreview();
		}
	}

	private (List<char> Colours, List<int> Groups)? ParseSockets(string? layout, out string? error)
	{
		error = null;
		List<char> list = new List<char>();
		List<int> list2 = new List<int>();
		string[] array = (layout ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (string obj in array)
		{
			int num = 0;
			string text = obj;
			foreach (char c in text)
			{
				if (c != '-')
				{
					bool flag;
					switch (c)
					{
					case 'B':
					case 'G':
					case 'R':
					case 'W':
						flag = true;
						break;
					default:
						flag = false;
						break;
					}
					if (!flag)
					{
						error = L.Text("'{0}' is not a socket colour (R, G, B or W)", new object[1] { c });
						return null;
					}
					list.Add(c);
					num++;
				}
			}
			if (num > 0)
			{
				list2.Add(num);
			}
		}
		if ((object)_base != null && list.Count > _base.Sockets)
		{
			error = L.Text("{0} has room for at most {1} sockets", new object[2]
			{
				BaseName(_base),
				_base.Sockets
			});
			return null;
		}
		return (list, list2);
	}

	private void ShowSockets()
	{
		SocketPalette.Children.Clear();
		(List<char>, List<int>)? tuple = ParseSockets(_item.Sockets, out string error);
		if (!tuple.HasValue)
		{
			SocketError.Text = error;
			SocketError.Visibility = Visibility.Visible;
			return;
		}
		var (colours, groups) = tuple.GetValueOrDefault();
		SocketError.Visibility = Visibility.Collapsed;
		SocketPalette.Children.Add(SocketView(colours, groups, 14.0));
	}

	private static FrameworkElement SocketView(IReadOnlyList<char> colours, IReadOnlyList<int> groups, double size)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		int num = 0;
		foreach (int group in groups)
		{
			int num2 = 0;
			while (num2 < group)
			{
				if (num2 > 0)
				{
					stackPanel.Children.Add(new Rectangle
					{
						Width = size / 2.0,
						Height = 3.0,
						Fill = Theme.Brush("Shell.TextSecondary"),
						VerticalAlignment = VerticalAlignment.Center
					});
				}
				stackPanel.Children.Add(new Ellipse
				{
					Width = size,
					Height = size,
					Fill = new SolidColorBrush(SocketColour(colours[num])),
					Stroke = Theme.Brush("Shell.Border"),
					StrokeThickness = 1.0
				});
				num2++;
				num++;
			}
			stackPanel.Children.Add(new Border
			{
				Width = size / 2.0
			});
		}
		return stackPanel;
	}

	private static Color SocketColour(char c)
	{
		return c switch
		{
			'R' => Color.FromRgb(210, 58, 58), 
			'G' => Color.FromRgb(76, 176, 76), 
			'B' => Color.FromRgb(74, 120, 224), 
			_ => Color.FromRgb(232, 232, 232), 
		};
	}

	private void NameChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_updating)
		{
			CraftedItem item = _item;
			object obj;
			if (!(NameFirst.SelectedItem is RareWordRow rareWordRow) || !(NameSecond.SelectedItem is RareWordRow rareWordRow2))
			{
				obj = null;
			}
			else
			{
				int num = 2;
				obj = new List<uint>(num);
				CollectionsMarshal.SetCount((List<uint>)obj, num);
				Span<uint> span = CollectionsMarshal.AsSpan((List<uint>?)obj);
				span[0] = rareWordRow.Key;
				span[1] = rareWordRow2.Key;
			}
			item.Name = (List<uint>?)obj;
			ShowPreview();
		}
	}

	private void RandomName(object sender, RoutedEventArgs e)
	{
		if (_catalog != null)
		{
			List<RareWord> list = _catalog.Words.Where((RareWord w) => w.List == 1).ToList();
			List<RareWord> list2 = _catalog.Words.Where((RareWord w) => w.List == 2).ToList();
			if (list.Count != 0 && list2.Count != 0)
			{
				CraftedItem item = _item;
				int num = 2;
				List<uint> list3 = new List<uint>(num);
				CollectionsMarshal.SetCount(list3, num);
				Span<uint> span = CollectionsMarshal.AsSpan(list3);
				span[0] = list[Random.Shared.Next(list.Count)].Key;
				span[1] = list2[Random.Shared.Next(list2.Count)].Key;
				item.Name = list3;
				ShowItem();
			}
		}
	}

	private void ClearMods(object sender, RoutedEventArgs e)
	{
		_item.Mods.Clear();
		ShowItem();
	}

	private void ShowItem()
	{
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		_updating = true;
		try
		{
			Editor.IsEnabled = (object)_base != null;
			Button saveButton = SaveButton;
			Button giveButton = GiveButton;
			bool flag = (CopyButton.IsEnabled = (object)_base != null);
			bool isEnabled = (giveButton.IsEnabled = flag);
			saveButton.IsEnabled = isEnabled;
			if ((object)_base == null)
			{
				BaseTitle.Text = L.Text("Choose a base on the left", Array.Empty<object>());
				BaseSummary.Text = "";
				BaseIcon.Kind = (PackIconKind)387;
			}
			else
			{
				BaseTitle.Text = BaseName(_base);
				BaseSummary.Text = BaseDetail(_base);
				BaseIcon.Kind = IconOf(_base.Class);
			}
			string key;
			foreach (KeyValuePair<string, RadioButton> rarityButton in _rarityButtons)
			{
				rarityButton.Deconstruct(out key, out var value);
				string text = key;
				value.IsChecked = text == _item.Rarity;
			}
			foreach (KeyValuePair<string, ToggleButton> stateButton in _stateButtons)
			{
				stateButton.Deconstruct(out key, out var value2);
				string text2 = key;
				isEnabled = text2 switch
				{
					"searing" => HasEldritch(28), 
					"eater" => HasEldritch(29), 
					"relic" => _item.Relic, 
					_ => _item.States.Contains(text2), 
				};
				value2.IsChecked = isEnabled;
			}
			LevelSlider.Value = _item.ItemLevel;
			LevelBox.Text = _item.ItemLevel.ToString();
			StackPanel qualityPanel = QualityPanel;
			CraftBase? craftBase = _base;
			qualityPanel.Visibility = ((((object)craftBase != null && !craftBase.Quality) || GemMode) ? Visibility.Collapsed : Visibility.Visible);
			QualitySlider.Value = _item.Quality;
			QualityBox.Text = _item.Quality.ToString();
			SocketPanel.Visibility = (((object)_base == null || _base.Sockets <= 0 || GemMode) ? Visibility.Collapsed : Visibility.Visible);
			if (SocketBox.Text != (_item.Sockets ?? ""))
			{
				SocketBox.Text = _item.Sockets ?? "";
			}
			ShowSockets();
			if ((object)_base != null && !CrucibleClasses.Contains(_base.Class) && _item.Crucible.Count > 0)
			{
				_item.Crucible.Clear();
			}
			CruciblePanel.Visibility = (((object)_base == null || !CrucibleClasses.Contains(_base.Class) || GemMode) ? Visibility.Collapsed : Visibility.Visible);
			ShowCrucible();
			GemPanel.Visibility = ((!GemMode) ? Visibility.Collapsed : Visibility.Visible);
			if (GemMode)
			{
				GemLevelSlider.Value = Math.Clamp(_item.GemLevel ?? 20, 1, 20);
				GemLevelBox.Text = (_item.GemLevel ?? 20).ToString();
				GemQualitySlider.Value = Math.Clamp(_item.Quality, 0, 20);
				GemQualityBox.Text = _item.Quality.ToString();
				ShowSoulCore();
			}
			NamePanel.Visibility = ((!(_item.Rarity == "rare")) ? Visibility.Collapsed : Visibility.Visible);
			ComboBox nameFirst = NameFirst;
			List<uint> name = _item.Name;
			object selectedItem;
			if (name != null && name.Count == 2)
			{
				uint a = name[0];
				selectedItem = NameFirst.Items.OfType<RareWordRow>().FirstOrDefault((RareWordRow w) => w.Key == a);
			}
			else
			{
				selectedItem = null;
			}
			nameFirst.SelectedItem = selectedItem;
			ComboBox nameSecond = NameSecond;
			name = _item.Name;
			object selectedItem2;
			if (name != null && name.Count == 2)
			{
				uint b = name[1];
				selectedItem2 = NameSecond.Items.OfType<RareWordRow>().FirstOrDefault((RareWordRow w) => w.Key == b);
			}
			else
			{
				selectedItem2 = null;
			}
			nameSecond.SelectedItem = selectedItem2;
			LabelBox.Text = _item.Label;
			ShowModRows();
		}
		finally
		{
			_updating = false;
		}
		ShowPreview();
		ShowMods();
	}

	private CraftUnique? UniqueOfItem()
	{
		string name = _item.Unique;
		if (name == null || name.Length <= 0)
		{
			return null;
		}
		return _catalog?.Uniques.FirstOrDefault((CraftUnique u) => u.Name == name);
	}

	private string KindOf(CraftMod mod, CraftedMod m)
	{
		if (m.Section == "random")
		{
			return L.Text("Random", Array.Empty<object>());
		}
		return (!(m.Section == "enchant")) ? (mod.Generation switch
		{
			1 => (mod.Domain == 9) ? L.Text("Crafted prefix", Array.Empty<object>()) : L.Text("Prefix", Array.Empty<object>()), 
			2 => (mod.Domain == 9) ? L.Text("Crafted suffix", Array.Empty<object>()) : L.Text("Suffix", Array.Empty<object>()), 
			5 => L.Text("Corruption", Array.Empty<object>()), 
			28 => L.Text("Exarch", Array.Empty<object>()), 
			29 => L.Text("Eater", Array.Empty<object>()), 
			_ => (m.Section == "implicit") ? L.Text("Implicit", Array.Empty<object>()) : L.Text("Modifier", Array.Empty<object>()), 
		}) : L.Text("Enchantment", Array.Empty<object>());
	}

	private void ShowModRows()
	{
		ModRows.Children.Clear();
		NoMods.Visibility = ((_item.Mods.Count != 0) ? Visibility.Collapsed : Visibility.Visible);
		if (_catalog == null)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		Dictionary<int, int> families = new Dictionary<int, int>();
		foreach (CraftedMod mod in _item.Mods)
		{
			CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault(mod.Id);
			if ((object)valueOrDefault == null || !(mod.Section == "explicit"))
			{
				continue;
			}
			if (valueOrDefault.Prefix)
			{
				num++;
			}
			if (valueOrDefault.Suffix)
			{
				num2++;
			}
			foreach (int family in valueOrDefault.Families)
			{
				families[family] = families.GetValueOrDefault(family) + 1;
			}
		}
		int affixLimit = AffixLimit;
		AffixCount.Text = L.Text("prefixes {0}/{1} · suffixes {2}/{3}", new object[4] { num, affixLimit, num2, affixLimit });
		AffixCount.Foreground = ((num > affixLimit || num2 > affixLimit) ? Theme.Brush("Shell.Warning") : Theme.Brush("Shell.TextSecondary"));
		for (int i = 0; i < _item.Mods.Count; i++)
		{
			CraftedMod craftedMod = _item.Mods[i];
			CraftMod valueOrDefault2 = _catalog.Mods.GetValueOrDefault(craftedMod.Id);
			if ((object)valueOrDefault2 != null)
			{
				bool clash = craftedMod.Section == "explicit" && valueOrDefault2.Families.Any((int f) => families.GetValueOrDefault(f) > 1);
				ModRows.Children.Add(ModCard(craftedMod, valueOrDefault2, clash));
			}
		}
	}

	private FrameworkElement ModCard(CraftedMod m, CraftMod mod, bool clash)
	{
		CrafterCatalog catalog = _catalog;
		Border border = new Border
		{
			Background = Theme.Brush("Shell.RowAlt"),
			BorderBrush = (clash ? Theme.Brush("Shell.Warning") : Theme.Brush("Shell.Border")),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(10.0, 8.0, 6.0, 8.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		DockPanel dockPanel = (DockPanel)(border.Child = new DockPanel());
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		DockPanel.SetDock(dockPanel2, Dock.Top);
		dockPanel.Children.Add(dockPanel2);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		DockPanel.SetDock(stackPanel, Dock.Right);
		dockPanel2.Children.Add(stackPanel);
		stackPanel.Children.Add(IconButton((PackIconKind)1737, L.Text("Move up", Array.Empty<object>()), delegate
		{
			Move(-1);
		}));
		stackPanel.Children.Add(IconButton((PackIconKind)1718, L.Text("Move down", Array.Empty<object>()), delegate
		{
			Move(1);
		}));
		stackPanel.Children.Add(IconButton((PackIconKind)1891, L.Text("Remove", Array.Empty<object>()), delegate
		{
			_item.Mods.Remove(m);
			ShowItem();
		}));
		Border element = new Border
		{
			Style = (Style)FindResource("Crafter.Tag"),
			Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
			Child = new TextBlock
			{
				Text = KindOf(mod, m),
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold,
				TextWrapping = TextWrapping.NoWrap
			}
		};
		DockPanel.SetDock(element, Dock.Left);
		dockPanel2.Children.Add(element);
		string text = _display?.ModName(mod) ?? "";
		if (text.Length > 0)
		{
			Border element2 = new Border
			{
				Style = (Style)FindResource("Crafter.Tag"),
				Margin = new Thickness(4.0, 0.0, 8.0, 0.0),
				ToolTip = L.Text("Modifier name", Array.Empty<object>()),
				Child = new TextBlock
				{
					Text = text,
					FontSize = 11.0,
					FontWeight = FontWeights.SemiBold,
					TextWrapping = TextWrapping.NoWrap
				}
			};
			DockPanel.SetDock(element2, Dock.Left);
			dockPanel2.Children.Add(element2);
		}
		if (m.Section == "random")
		{
			CraftUnique craftUnique = UniqueOfItem();
			if ((object)craftUnique != null)
			{
				IReadOnlyList<CraftMod> readOnlyList = catalog.UniquePool(craftUnique);
				if (readOnlyList != null && readOnlyList.Count > 1)
				{
					ComboBox poolBox = new ComboBox
					{
						Margin = new Thickness(6.0, 0.0, 8.0, 0.0),
						MinWidth = 180.0,
						MaxWidth = 360.0,
						VerticalAlignment = VerticalAlignment.Center,
						FontSize = 12.0,
						ToolTip = L.Text("{0} modifiers to choose from", new object[1] { readOnlyList.Count })
					};
					AutomationProperties.SetName((DependencyObject)(object)poolBox, L.Text("Random modifier", Array.Empty<object>()));
					foreach (CraftMod item3 in readOnlyList)
					{
						List<int> list = new List<int>();
						list.AddRange(item3.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)));
						IReadOnlyList<int> values = new List<int>(list);
						List<string> list2 = (_display?.Lines(item3, values) ?? catalog.Lines(item3, values)).ToList();
						poolBox.Items.Add(new ComboBoxItem
						{
							Content = new TextBlock
							{
								Text = (list2.FirstOrDefault() ?? item3.Id),
								TextTrimming = TextTrimming.CharacterEllipsis,
								TextWrapping = TextWrapping.NoWrap,
								MaxWidth = 320.0
							},
							Tag = item3,
							ToolTip = string.Join("\n", list2)
						});
					}
					poolBox.SelectedIndex = readOnlyList.ToList().FindIndex((CraftMod c) => c.Id == mod.Id);
					poolBox.SelectionChanged += delegate
					{
						if (poolBox.SelectedItem is ComboBoxItem { Tag: CraftMod tag } && tag.Id != m.Id)
						{
							_item.Mods[_item.Mods.IndexOf(m)] = NewMod(tag, "random");
							ShowItem();
						}
					};
					DockPanel.SetDock(poolBox, Dock.Left);
					dockPanel2.Children.Add(poolBox);
				}
			}
		}
		int num = PoolOf(mod, m.Section);
		IReadOnlyList<CraftMod> readOnlyList3;
		if (num < 0)
		{
			IReadOnlyList<CraftMod> readOnlyList2 = Array.Empty<CraftMod>();
			readOnlyList3 = readOnlyList2;
		}
		else
		{
			readOnlyList3 = catalog.Tiers(num, mod);
		}
		IReadOnlyList<CraftMod> readOnlyList4 = readOnlyList3;
		if (readOnlyList4.Count > 1)
		{
			ComboBox tierBox = new ComboBox
			{
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				MinWidth = 64.0,
				VerticalAlignment = VerticalAlignment.Center,
				FontSize = 12.0
			};
			for (int num2 = 0; num2 < readOnlyList4.Count; num2++)
			{
				tierBox.Items.Add(new ComboBoxItem
				{
					Content = L.Text("T{0} · level {1}", new object[2]
					{
						num2 + 1,
						readOnlyList4[num2].Level
					}),
					Tag = readOnlyList4[num2]
				});
			}
			tierBox.SelectedIndex = readOnlyList4.ToList().FindIndex((CraftMod t) => t.Id == mod.Id);
			tierBox.SelectionChanged += delegate
			{
				if (tierBox.SelectedItem is ComboBoxItem { Tag: CraftMod tag } && tag.Id != m.Id)
				{
					CraftedMod value = NewMod(tag, m.Section);
					_item.Mods[_item.Mods.IndexOf(m)] = value;
					ShowItem();
				}
			};
			DockPanel.SetDock(tierBox, Dock.Left);
			dockPanel2.Children.Add(tierBox);
		}
		CraftCluster craftCluster = _base?.Cluster;
		if ((object)craftCluster != null)
		{
			IReadOnlyList<(int, string)> sockets = craftCluster.Sockets;
			if (sockets != null && sockets.Count > 1 && craftCluster.Sockets.Any<(int, string)>(((int Count, string Mod) s) => s.Mod == mod.Id))
			{
				ComboBox socketBox = new ComboBox
				{
					Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
					MinWidth = 48.0,
					VerticalAlignment = VerticalAlignment.Center,
					FontSize = 12.0,
					ToolTip = L.Text("Jewel sockets", Array.Empty<object>())
				};
				AutomationProperties.SetName((DependencyObject)(object)socketBox, L.Text("Jewel sockets", Array.Empty<object>()));
				foreach (var socket in craftCluster.Sockets)
				{
					int item = socket.Count;
					string item2 = socket.Mod;
					CraftMod valueOrDefault = catalog.Mods.GetValueOrDefault(item2);
					if ((object)valueOrDefault != null)
					{
						socketBox.Items.Add(new ComboBoxItem
						{
							Content = item.ToString(),
							Tag = valueOrDefault
						});
					}
				}
				socketBox.SelectedIndex = socketBox.Items.Cast<ComboBoxItem>().ToList().FindIndex((ComboBoxItem i) => ((CraftMod)i.Tag).Id == mod.Id);
				socketBox.SelectionChanged += delegate
				{
					if (socketBox.SelectedItem is ComboBoxItem { Tag: CraftMod tag } && tag.Id != m.Id)
					{
						_item.Mods[_item.Mods.IndexOf(m)] = new CraftedMod
						{
							Id = tag.Id,
							Section = m.Section,
							Values = tag.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToList()
						};
						ShowItem();
					}
				};
				DockPanel.SetDock(socketBox, Dock.Left);
				dockPanel2.Children.Add(socketBox);
			}
		}
		TextBlock text2 = new TextBlock
		{
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
			FontWeight = FontWeights.SemiBold
		};
		ShowText();
		dockPanel2.Children.Add(text2);
		StackPanel stackPanel2 = new StackPanel();
		dockPanel.Children.Add(stackPanel2);
		if (clash)
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = L.Text("Another modifier of the same group is on the item: the game would not roll both.", Array.Empty<object>()),
				Foreground = Theme.Brush("Shell.Warning"),
				FontSize = 11.5,
				TextWrapping = TextWrapping.Wrap
			});
		}
		for (int num3 = 0; num3 < mod.Stats.Count; num3++)
		{
			CraftStat craftStat = mod.Stats[num3];
			int index = num3;
			while (m.Values.Count <= index)
			{
				m.Values.Add(craftStat.Max);
			}
			(int, int) tuple = CrafterCatalog.Range(_base, m, mod, index);
			int min = tuple.Item1;
			int max = tuple.Item2;
			CraftCluster craftCluster2 = _base?.Cluster;
			if ((object)craftCluster2 != null && craftCluster2.Passives == mod.Id && craftStat.Id == "local_jewel_expansion_passive_node_index" && craftCluster2.Themes.Count > 0)
			{
				DockPanel dockPanel3 = new DockPanel
				{
					Margin = new Thickness(0.0, 2.0, 6.0, 2.0)
				};
				TextBlock textBlock = new TextBlock
				{
					Text = L.Text("Small passives grant", Array.Empty<object>()),
					Width = 190.0,
					FontSize = 11.0,
					VerticalAlignment = VerticalAlignment.Center,
					TextTrimming = TextTrimming.CharacterEllipsis,
					TextWrapping = TextWrapping.NoWrap
				};
				textBlock.SetResourceReference(TextBlock.ForegroundProperty, "Shell.TextSecondary");
				DockPanel.SetDock(textBlock, Dock.Left);
				dockPanel3.Children.Add(textBlock);
				ComboBox themeBox = new ComboBox
				{
					FontSize = 12.0,
					VerticalAlignment = VerticalAlignment.Center
				};
				AutomationProperties.SetName((DependencyObject)(object)themeBox, L.Text("Small passives grant", Array.Empty<object>()));
				foreach (CraftTheme theme in craftCluster2.Themes)
				{
					themeBox.Items.Add(new ComboBoxItem
					{
						Content = _display.ThemeName(theme),
						Tag = theme,
						ToolTip = string.Join("\n", _display.ThemeLines(theme))
					});
				}
				themeBox.SelectedIndex = craftCluster2.Themes.ToList().FindIndex((CraftTheme t) => t.Value == m.Values[index]);
				themeBox.SelectionChanged += delegate
				{
					if (!_updating && themeBox.SelectedItem is ComboBoxItem { Tag: CraftTheme tag } && tag.Value != m.Values[index])
					{
						m.Values[index] = tag.Value;
						ShowItem();
					}
				};
				dockPanel3.Children.Add(themeBox);
				stackPanel2.Children.Add(dockPanel3);
				continue;
			}
			DockPanel dockPanel4 = new DockPanel
			{
				Margin = new Thickness(0.0, 2.0, 6.0, 0.0)
			};
			TextBlock textBlock2 = new TextBlock
			{
				Text = _display.StatLabel(craftStat),
				Width = 190.0,
				FontSize = 11.0,
				TextTrimming = TextTrimming.CharacterEllipsis,
				TextWrapping = TextWrapping.NoWrap,
				ToolTip = craftStat.Id
			};
			textBlock2.SetResourceReference(TextBlock.ForegroundProperty, "Shell.TextSecondary");
			DockPanel.SetDock(textBlock2, Dock.Left);
			dockPanel4.Children.Add(textBlock2);
			TextBox box = new TextBox
			{
				Width = 64.0,
				Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
				TextAlignment = TextAlignment.Center,
				Text = m.Values[index].ToString(),
				ToolTip = L.Text("{0} to {1}; any whole number is accepted", new object[2] { min, max })
			};
			DockPanel.SetDock(box, Dock.Right);
			dockPanel4.Children.Add(box);
			if (min == max)
			{
				dockPanel4.Children.Add(new TextBlock
				{
					Text = L.Text("fixed", Array.Empty<object>()),
					FontSize = 11.0,
					Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
					Foreground = Theme.Brush("Shell.TextSecondary"),
					VerticalAlignment = VerticalAlignment.Center
				});
			}
			else
			{
				Slider slider = new Slider
				{
					Minimum = min,
					Maximum = max,
					Value = Math.Clamp(m.Values[index], min, max),
					IsSnapToTickEnabled = true,
					TickFrequency = 1.0,
					VerticalAlignment = VerticalAlignment.Center
				};
				slider.ValueChanged += delegate
				{
					if (!_updating)
					{
						m.Values[index] = (int)slider.Value;
						box.Text = m.Values[index].ToString();
						ShowText();
						ShowPreview();
					}
				};
				box.Tag = slider;
				dockPanel4.Children.Add(slider);
			}
			box.LostFocus += delegate
			{
				Typed();
			};
			box.KeyDown += delegate(object _, KeyEventArgs e)
			{
				//IL_0001: Unknown result type (might be due to invalid IL or missing references)
				//IL_0007: Invalid comparison between Unknown and I4
				if ((int)e.Key == 6)
				{
					Typed();
					e.Handled = true;
				}
			};
			stackPanel2.Children.Add(dockPanel4);
			void Typed()
			{
				if (!int.TryParse(box.Text, out var result))
				{
					box.Text = m.Values[index].ToString();
				}
				else
				{
					m.Values[index] = result;
					if (box.Tag is Slider slider2)
					{
						_updating = true;
						slider2.Value = Math.Clamp(result, min, max);
						_updating = false;
					}
					ShowText();
					ShowPreview();
				}
			}
		}
		return border;
		void Move(int by)
		{
			int num4 = _item.Mods.IndexOf(m);
			int num5 = Math.Clamp(num4 + by, 0, _item.Mods.Count - 1);
			if (num4 >= 0 && num4 != num5)
			{
				_item.Mods.RemoveAt(num4);
				_item.Mods.Insert(num5, m);
				ShowItem();
			}
		}
		void ShowText()
		{
			text2.Text = ModLine(m, mod);
		}
	}

	private static IReadOnlyList<int> CrucibleTiers(CraftMod mod)
	{
		return mod.WTreeTiers ?? Array.Empty<int>();
	}

	private static string CrucibleTierText(CraftMod mod)
	{
		IReadOnlyList<int> readOnlyList = CrucibleTiers(mod);
		if (readOnlyList == null || readOnlyList.Count <= 0)
		{
			return "";
		}
		return string.Join("–", from n in Enumerable.Range(readOnlyList[0], readOnlyList[readOnlyList.Count - 1] - readOnlyList[0] + 1)
			select $"T{n}");
	}

	private void ShowCrucible()
	{
		CrucibleRows.Children.Clear();
		if (!CrucibleCapable || _catalog == null)
		{
			CrucibleHint.Text = "";
			return;
		}
		if (_crucibleUnlimited == null)
		{
			_crucibleUnlimited = new CheckBox
			{
				Content = L.Text("Unlimited", Array.Empty<object>()),
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
				ToolTip = L.Text("List every weapon class's affixes in every tier, not only this base's class", Array.Empty<object>())
			};
			_crucibleUnlimited.Checked += delegate
			{
				ShowCruciblePicksFor();
			};
			_crucibleUnlimited.Unchecked += delegate
			{
				ShowCruciblePicksFor();
			};
		}
		CrucibleRows.Children.Add(_crucibleUnlimited);
		for (int num = 1; num <= 5; num++)
		{
			int num2 = num - 1;
			if (num2 < _item.Crucible.Count)
			{
				CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault(_item.Crucible[num2].Id);
				if ((object)valueOrDefault != null)
				{
					CrucibleRows.Children.Add(CrucibleCard(num2, _item.Crucible[num2], valueOrDefault));
					continue;
				}
			}
			if (num2 <= _item.Crucible.Count)
			{
				Button pick = new Button
				{
					Style = (Style)FindResource("Shell.Button"),
					Content = L.Text("Choose affix…", Array.Empty<object>()),
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
					HorizontalAlignment = HorizontalAlignment.Left
				};
				AutomationProperties.SetName((DependencyObject)(object)pick, L.Text("Choose affix…", Array.Empty<object>()));
				int column2 = num2;
				pick.Click += delegate
				{
					OpenCruciblePicker(column2, pick);
				};
				CrucibleRows.Children.Add(pick);
			}
			else
			{
				Button button = new Button
				{
					Style = (Style)FindResource("Shell.Button"),
					Content = L.Text("Choose affix…", Array.Empty<object>()),
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
					HorizontalAlignment = HorizontalAlignment.Left,
					IsEnabled = false
				};
				button.ToolTip = L.Text("Pick the tiers before this one first: the tree allocates a connected chain.", Array.Empty<object>());
				CrucibleRows.Children.Add(button);
			}
		}
		CrucibleHint.Text = ((_item.Crucible.Count == 0) ? L.Text("Pick one affix per tier, T1 to T5: the crafted tree allocates them in a connected chain, and adds a few random unallocated nodes the player can choose in game.", Array.Empty<object>()) : L.Text("The next tier is T{0}.", new object[1] { _item.Crucible.Count + 1 }));
	}

	private FrameworkElement CrucibleCard(int column, CraftedCrucibleNode node, CraftMod mod)
	{
		_ = _catalog;
		Border border = new Border
		{
			Background = Theme.Brush("Shell.RowAlt"),
			BorderBrush = Theme.Brush("Shell.Border"),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(10.0, 8.0, 6.0, 8.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		DockPanel dockPanel = (DockPanel)(border.Child = new DockPanel());
		DockPanel head = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		DockPanel.SetDock(head, Dock.Top);
		dockPanel.Children.Add(head);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		DockPanel.SetDock(stackPanel, Dock.Right);
		head.Children.Add(stackPanel);
		stackPanel.Children.Add(IconButton((PackIconKind)6485, L.Text("Replace", Array.Empty<object>()), delegate
		{
			OpenCruciblePicker(column, head);
		}));
		stackPanel.Children.Add(IconButton((PackIconKind)1891, L.Text("Remove", Array.Empty<object>()), delegate
		{
			while (_item.Crucible.Count > column)
			{
				_item.Crucible.RemoveAt(_item.Crucible.Count - 1);
			}
			ShowItem();
		}));
		Border element = new Border
		{
			Style = (Style)FindResource("Crafter.Tag"),
			Child = new TextBlock
			{
				Text = $"T{column + 1}",
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold
			}
		};
		DockPanel.SetDock(element, Dock.Left);
		head.Children.Add(element);
		TextBlock text = new TextBlock
		{
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
			FontWeight = FontWeights.SemiBold
		};
		ShowText();
		head.Children.Add(text);
		StackPanel stackPanel2 = new StackPanel();
		dockPanel.Children.Add(stackPanel2);
		for (int num = 0; num < mod.Stats.Count; num++)
		{
			CraftStat craftStat = mod.Stats[num];
			int index = num;
			while (node.Values.Count <= index)
			{
				node.Values.Add(Math.Max(craftStat.Min, craftStat.Max));
			}
			int min = craftStat.Min;
			int max = craftStat.Max;
			int max2 = max;
			int min2 = min;
			DockPanel dockPanel2 = new DockPanel
			{
				Margin = new Thickness(0.0, 2.0, 6.0, 0.0)
			};
			TextBlock textBlock = new TextBlock
			{
				Text = (_display?.StatLabel(craftStat) ?? craftStat.Id),
				Width = 190.0,
				FontSize = 11.0,
				TextTrimming = TextTrimming.CharacterEllipsis,
				TextWrapping = TextWrapping.NoWrap,
				ToolTip = craftStat.Id
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "Shell.TextSecondary");
			DockPanel.SetDock(textBlock, Dock.Left);
			dockPanel2.Children.Add(textBlock);
			TextBox box = new TextBox
			{
				Width = 64.0,
				Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
				TextAlignment = TextAlignment.Center,
				Text = node.Values[index].ToString(),
				ToolTip = L.Text("{0} to {1}; any whole number is accepted", new object[2] { min2, max2 })
			};
			DockPanel.SetDock(box, Dock.Right);
			dockPanel2.Children.Add(box);
			if (min2 == max2)
			{
				dockPanel2.Children.Add(new TextBlock
				{
					Text = L.Text("fixed", Array.Empty<object>()),
					FontSize = 11.0,
					Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
					Foreground = Theme.Brush("Shell.TextSecondary"),
					VerticalAlignment = VerticalAlignment.Center
				});
			}
			else
			{
				Slider slider = new Slider
				{
					Minimum = min2,
					Maximum = max2,
					Value = Math.Clamp(node.Values[index], min2, max2),
					IsSnapToTickEnabled = true,
					TickFrequency = 1.0,
					VerticalAlignment = VerticalAlignment.Center
				};
				slider.ValueChanged += delegate
				{
					if (!_updating)
					{
						node.Values[index] = (int)slider.Value;
						box.Text = node.Values[index].ToString();
						ShowText();
						ShowPreview();
					}
				};
				box.Tag = slider;
				dockPanel2.Children.Add(slider);
			}
			box.LostFocus += delegate
			{
				Typed();
			};
			box.KeyDown += delegate(object _, KeyEventArgs e)
			{
				//IL_0001: Unknown result type (might be due to invalid IL or missing references)
				//IL_0007: Invalid comparison between Unknown and I4
				if ((int)e.Key == 6)
				{
					Typed();
					e.Handled = true;
				}
			};
			stackPanel2.Children.Add(dockPanel2);
			void Typed()
			{
				if (!int.TryParse(box.Text, out var result))
				{
					box.Text = node.Values[index].ToString();
				}
				else
				{
					node.Values[index] = result;
					if (box.Tag is Slider slider2)
					{
						_updating = true;
						slider2.Value = Math.Clamp(result, min2, max2);
						_updating = false;
					}
					ShowText();
					ShowPreview();
				}
			}
		}
		return border;
		void ShowText()
		{
			text.Text = string.Join("\n", _display?.Lines(mod, node.Values) ?? Array.Empty<string>());
		}
	}

	private IReadOnlyList<CruciblePickRow> CruciblePicks()
	{
		if (_cruciblePicks != null || _catalog == null || _display == null)
		{
			return _cruciblePicks ?? Array.Empty<CruciblePickRow>();
		}
		List<CruciblePickRow> list = new List<CruciblePickRow>();
		foreach (CraftMod item in _catalog.Mods.Values.Where((CraftMod m) => m.Generation == 31).OrderBy(delegate(CraftMod m)
		{
			IReadOnlyList<int> readOnlyList2 = CrucibleTiers(m);
			return (readOnlyList2 == null || readOnlyList2.Count <= 0) ? 9 : readOnlyList2[0];
		}).ThenBy<CraftMod, string>((CraftMod m) => m.Id, StringComparer.Ordinal))
		{
			IReadOnlyList<string> readOnlyList = _display.Lines(item);
			string text = ((readOnlyList.Count > 0) ? string.Join("\n", readOnlyList) : (item.Id + " (" + string.Join(", ", item.Stats.Select((CraftStat s) => s.Id)) + ")"));
			string text2 = string.Join(" · ", new string[4]
			{
				CrucibleTierText(item),
				_display.ModName(item),
				L.Text("item level {0}", new object[1] { item.Level }),
				item.Id
			}.Where((string s) => s.Length > 0));
			string search = $"{text}\n{item.Id}\n{item.Name}\n{text2}";
			list.Add(new CruciblePickRow(item, text, text2, search));
		}
		_cruciblePicks = list;
		return list;
	}

	private List<CruciblePickRow> CruciblePicksFor(int tier)
	{
		bool num = _crucibleUnlimited?.IsChecked == true;
		IEnumerable<CruciblePickRow> source = CruciblePicks();
		if (!num)
		{
			IReadOnlyList<string> source2 = _catalog?.ModPools.GetValueOrDefault("weapontree")?.ByClass.GetValueOrDefault(_base.Class) ?? Array.Empty<string>();
			HashSet<string> allowed = source2.ToHashSet();
			source = source.Where((CruciblePickRow p) => allowed.Contains(p.Mod.Id) && CrucibleTiers(p.Mod).Contains(tier));
		}
		return source.ToList();
	}

	private void ShowCruciblePicksFor()
	{
		if (_crucibleList != null)
		{
			Popup cruciblePicker = _cruciblePicker;
			if (cruciblePicker != null && cruciblePicker.IsOpen)
			{
				ShowCruciblePicks();
			}
		}
	}

	private void OpenCruciblePicker(int column, FrameworkElement anchor)
	{
		_crucibleColumn = column;
		if (_cruciblePicker == null)
		{
			_crucibleSearch = new TextBox();
			HintAssist.SetHint((DependencyObject)(object)_crucibleSearch, (object)L.Text("Search affixes", Array.Empty<object>()));
			_crucibleSearch.TextChanged += delegate
			{
				ShowCruciblePicks();
			};
			_crucibleList = new ListBox
			{
				Height = 320.0,
				MinWidth = 440.0,
				MaxWidth = 560.0
			};
			VirtualizingPanel.SetIsVirtualizing((DependencyObject)(object)_crucibleList, value: true);
			VirtualizingPanel.SetVirtualizationMode((DependencyObject)(object)_crucibleList, VirtualizationMode.Recycling);
			ScrollViewer.SetHorizontalScrollBarVisibility((DependencyObject)(object)_crucibleList, ScrollBarVisibility.Disabled);
			DataTemplate dataTemplate = new DataTemplate(typeof(CruciblePickRow));
			FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(StackPanel));
			FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(TextBlock));
			frameworkElementFactory2.SetBinding(TextBlock.TextProperty, new Binding("Text"));
			frameworkElementFactory2.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
			frameworkElementFactory2.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
			frameworkElementFactory2.SetValue(TextBlock.FontSizeProperty, 12.5);
			FrameworkElementFactory frameworkElementFactory3 = new FrameworkElementFactory(typeof(TextBlock));
			frameworkElementFactory3.SetBinding(TextBlock.TextProperty, new Binding("Detail"));
			frameworkElementFactory3.SetValue(TextBlock.FontSizeProperty, 11.0);
			frameworkElementFactory3.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
			frameworkElementFactory3.SetResourceReference(TextBlock.ForegroundProperty, "Shell.TextSecondary");
			frameworkElementFactory.AppendChild(frameworkElementFactory2);
			frameworkElementFactory.AppendChild(frameworkElementFactory3);
			dataTemplate.VisualTree = frameworkElementFactory;
			_crucibleList.ItemTemplate = dataTemplate;
			_crucibleList.MouseDoubleClick += CruciblePickDoubleClicked;
			_crucibleList.KeyDown += delegate(object _, KeyEventArgs e)
			{
				//IL_0001: Unknown result type (might be due to invalid IL or missing references)
				//IL_0007: Invalid comparison between Unknown and I4
				//IL_0017: Unknown result type (might be due to invalid IL or missing references)
				//IL_001e: Invalid comparison between Unknown and I4
				if ((int)e.Key == 6)
				{
					AssignCruciblePick();
					e.Handled = true;
				}
				if ((int)e.Key == 13)
				{
					_cruciblePicker.IsOpen = false;
					e.Handled = true;
				}
			};
			Border border = new Border
			{
				Background = Theme.Brush("Shell.Panel"),
				BorderBrush = Theme.Brush("Shell.Border"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(8.0),
				Child = new StackPanel()
			};
			TextBlock textBlock = new TextBlock
			{
				Margin = new Thickness(2.0, 0.0, 0.0, 6.0),
				FontWeight = FontWeights.SemiBold
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "Shell.TextSecondary");
			_crucibleHead = textBlock;
			((StackPanel)border.Child).Children.Add(textBlock);
			((StackPanel)border.Child).Children.Add(_crucibleSearch);
			((StackPanel)border.Child).Children.Add(_crucibleList);
			_cruciblePicker = new Popup
			{
				StaysOpen = false,
				AllowsTransparency = true,
				PlacementTarget = anchor,
				Placement = PlacementMode.Bottom,
				Child = border
			};
		}
		_crucibleSearch.Text = "";
		ShowCruciblePicks();
		_cruciblePicker.PlacementTarget = anchor;
		_cruciblePicker.IsOpen = true;
		_crucibleSearch.Focus();
	}

	private void CruciblePickDoubleClicked(object sender, MouseButtonEventArgs e)
	{
		if (!(e.OriginalSource is ScrollViewer))
		{
			AssignCruciblePick();
		}
	}

	private void ShowCruciblePicks()
	{
		if (_crucibleList == null)
		{
			return;
		}
		string search = _crucibleSearch.Text.Trim();
		int num = _crucibleColumn + 1;
		List<CruciblePickRow> list = CruciblePicksFor(num);
		if (_crucibleHead != null)
		{
			TextBlock? crucibleHead = _crucibleHead;
			CheckBox? crucibleUnlimited = _crucibleUnlimited;
			crucibleHead.Text = ((crucibleUnlimited != null && crucibleUnlimited.IsChecked == true) ? L.Text("Every weapon class, every tier", Array.Empty<object>()) : L.Text("{0}'s T{1} affixes", new object[2]
			{
				BaseName(_base),
				num
			}));
		}
		IEnumerable<CruciblePickRow> source;
		if (search.Length != 0)
		{
			source = list.Where((CruciblePickRow p) => Matches(p.Search, search));
		}
		else
		{
			IEnumerable<CruciblePickRow> enumerable = list;
			source = enumerable;
		}
		List<CruciblePickRow> list2 = source.ToList();
		_crucibleList.ItemsSource = list2;
		if (list2.Count > 0)
		{
			_crucibleList.SelectedIndex = 0;
		}
	}

	private void AssignCruciblePick()
	{
		if (_crucibleList?.SelectedItem is CruciblePickRow cruciblePickRow)
		{
			CraftedCrucibleNode craftedCrucibleNode = new CraftedCrucibleNode
			{
				Id = cruciblePickRow.Mod.Id,
				Values = cruciblePickRow.Mod.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToList()
			};
			while (_item.Crucible.Count < _crucibleColumn)
			{
				_item.Crucible.Add(new CraftedCrucibleNode
				{
					Id = cruciblePickRow.Mod.Id,
					Values = new List<int>()
				});
			}
			if (_item.Crucible.Count == _crucibleColumn)
			{
				_item.Crucible.Add(craftedCrucibleNode);
			}
			else
			{
				_item.Crucible[_crucibleColumn] = craftedCrucibleNode;
			}
			_cruciblePicker.IsOpen = false;
			ShowItem();
		}
	}

	internal IReadOnlyList<CrucibleExtraNode> RandomCrucibleNodes()
	{
		if (!CrucibleCapable || _catalog == null || _item.Crucible.Count == 0)
		{
			return Array.Empty<CrucibleExtraNode>();
		}
		Dictionary<int, List<CraftMod>> dictionary = (from m in (_catalog.ModPools.GetValueOrDefault("weapontree")?.ByClass.GetValueOrDefault(_base.Class) ?? Array.Empty<string>()).Select((string id) => _catalog.Mods.GetValueOrDefault(id)).OfType<CraftMod>()
			where m.Generation == 31
			group m by CrucibleTiers(m).FirstOrDefault()).ToDictionary((IGrouping<int, CraftMod> g) => g.Key, (IGrouping<int, CraftMod> g) => g.ToList());
		HashSet<string> used = _item.Crucible.Select((CraftedCrucibleNode n) => n.Id).ToHashSet<string>(StringComparer.Ordinal);
		Random shared = Random.Shared;
		List<CrucibleExtraNode> list = new List<CrucibleExtraNode>();
		HashSet<int>[] array = new HashSet<int>[5];
		for (int num = 0; num < array.Length; num++)
		{
			array[num] = new HashSet<int>();
		}
		for (int num2 = 0; num2 < _item.Crucible.Count && num2 < 5; num2++)
		{
			array[num2].Add(0);
		}
		int[] obj = new int[5] { 1, 2, 3, 0, 1 };
		obj[3] = ((shared.Next(2) == 0) ? 4 : 3);
		int[] array2 = obj;
		for (int num3 = 1; num3 <= 4; num3++)
		{
			int key = num3 + 1;
			while (array[num3].Count < array2[num3])
			{
				List<int> list2 = new List<int>();
				for (int num4 = 0; num4 <= num3; num4++)
				{
					if (!array[num3].Contains(num4) && array[num3 - 1].Overlaps(new List<int>(new int[2]
					{
						num4 - 1,
						num4
					})))
					{
						list2.Add(num4);
					}
				}
				if (list2.Count == 0 || !dictionary.TryGetValue(key, out var value))
				{
					break;
				}
				List<CraftMod> list3 = value.Where((CraftMod m) => !used.Contains(m.Id)).ToList();
				if (list3.Count == 0)
				{
					break;
				}
				int index = ((list2.Count > 1) ? shared.Next(list2.Count) : 0);
				int num5 = list2[index];
				CraftMod craftMod = list3[shared.Next(list3.Count)];
				used.Add(craftMod.Id);
				array[num3].Add(num5);
				list.Add(new CrucibleExtraNode(num3, num5, new CraftedCrucibleNode
				{
					Id = craftMod.Id,
					Values = craftMod.Stats.Select((CraftStat s) => Math.Max(s.Min, s.Max)).ToList()
				}));
			}
		}
		return list;
	}

	private Button IconButton(PackIconKind icon, string tip, Action click)
	{
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Expected O, but got Unknown
		//IL_007d: Expected O, but got Unknown
		Button obj = new Button
		{
			Style = (Style)FindResource("Shell.IconButton"),
			Width = 26.0,
			Height = 26.0,
			ToolTip = tip
		};
		PackIcon val = new PackIcon
		{
			Kind = icon
		};
		((FrameworkElement)val).Width = 16.0;
		((FrameworkElement)val).Height = 16.0;
		obj.Content = (object)val;
		AutomationProperties.SetName((DependencyObject)(object)obj, tip);
		obj.Click += delegate
		{
			click();
		};
		return obj;
	}

	private int PoolOf(CraftMod mod, string section)
	{
		if ((object)_base == null || _catalog == null)
		{
			return -1;
		}
		foreach (string key in _base.Pools.Keys)
		{
			bool flag = section == "implicit";
			bool flag2 = ((key == "corrupted" || key == "eldritch") ? true : false);
			if (flag == flag2)
			{
				int num = _catalog.PoolId(_base, key, _item.Mods);
				if (_catalog.Pools.TryGetValue(num, out IReadOnlyList<CraftMod> value) && value.Any((CraftMod p) => p.Id == mod.Id))
				{
					return num;
				}
			}
		}
		return -1;
	}

	private string ModLine(CraftedMod m, CraftMod mod)
	{
		if (m.Id == "GrantedPassive" && m.Values.Count > 0 && _anointByGraph.TryGetValue(m.Values[0], out CraftAnoint value))
		{
			return L.Text("Allocates {0}", new object[1] { value.Name }) + " · " + value.OilText;
		}
		IReadOnlyList<string> readOnlyList = _display.Lines(_base, m, mod);
		if (readOnlyList.Count <= 0)
		{
			return mod.Id + ": " + string.Join(", ", m.Values);
		}
		return string.Join("\n", readOnlyList);
	}

	private static Brush GameColour(string what)
	{
		Color color = ((Theme.Brush("Shell.Background") is SolidColorBrush solidColorBrush) ? solidColorBrush.Color : Colors.White);
		Color color2;
		switch (what)
		{
		case "magic":
		case "mod":
			color2 = Color.FromRgb(136, 136, byte.MaxValue);
			break;
		case "rare":
			color2 = Color.FromRgb(byte.MaxValue, byte.MaxValue, 119);
			break;
		case "unique":
			color2 = Color.FromRgb(175, 96, 37);
			break;
		case "crafted":
			color2 = Color.FromRgb(180, 180, byte.MaxValue);
			break;
		case "corrupted":
			color2 = Color.FromRgb(210, 0, 0);
			break;
		case "fractured":
			color2 = Color.FromRgb(162, 145, 98);
			break;
		default:
			color2 = ((SolidColorBrush)Theme.Brush("Shell.Text")).Color;
			break;
		}
		SolidColorBrush solidColorBrush2 = new SolidColorBrush(ThemePalette.Ensure(color2, new Color[1] { color }, 4.5));
		((Freezable)solidColorBrush2).Freeze();
		return solidColorBrush2;
	}

	private static Brush Tint(Brush brush, byte alpha)
	{
		SolidColorBrush obj = new SolidColorBrush(((SolidColorBrush)brush).Color)
		{
			Opacity = (double)(int)alpha / 255.0
		};
		((Freezable)obj).Freeze();
		return obj;
	}

	private string ItemName()
	{
		if ((object)_base == null || _catalog == null)
		{
			return "";
		}
		if (_item.Rarity == "magic")
		{
			List<CraftMod> source = (from m in _item.Mods
				where m.Section == "explicit"
				select _catalog.Mods.GetValueOrDefault(m.Id)).OfType<CraftMod>().ToList();
			string text = _display.ModName(source.FirstOrDefault((CraftMod m) => m.Prefix));
			string text2 = _display.ModName(source.FirstOrDefault((CraftMod m) => m.Suffix));
			return string.Join(" ", new string[3]
			{
				text,
				BaseName(_base),
				text2
			}.Where((string s) => s.Length > 0));
		}
		return BaseName(_base);
	}

	private void ShowPreview()
	{
		PreviewTitle.Children.Clear();
		PreviewBody.Children.Clear();
		if ((object)_base == null || _catalog == null)
		{
			PreviewHeader.Background = Brushes.Transparent;
			PreviewCard.BorderBrush = Theme.Brush("Shell.Border");
			PreviewBody.Children.Add(new TextBlock
			{
				Text = L.Text("The item shows here as you make it.", Array.Empty<object>()),
				Foreground = Theme.Brush("Shell.TextSecondary"),
				TextWrapping = TextWrapping.Wrap
			});
			return;
		}
		Brush rarity = GameColour((_item.Rarity == "normal") ? "normal" : _item.Rarity);
		PreviewCard.BorderBrush = Tint(rarity, 160);
		PreviewHeader.Background = Tint(rarity, 40);
		if (_item.Rarity == "rare")
		{
			List<uint> name = _item.Name;
			string text;
			if (name != null && name.Count == 2)
			{
				uint a = name[0];
				uint b = name[1];
				text = NameFirst.Items.OfType<RareWordRow>().FirstOrDefault((RareWordRow w) => w.Key == a)?.Text + NameSecond.Items.OfType<RareWordRow>().FirstOrDefault((RareWordRow w) => w.Key == b)?.Text;
			}
			else
			{
				text = L.Text("(random name)", Array.Empty<object>());
			}
			string text2 = text;
			PreviewTitle.Children.Add(Title(text2));
		}
		string error = _item.Unique;
		if (error != null && error.Length > 0)
		{
			string text3 = (_catalog?.Uniques.FirstOrDefault((CraftUnique u) => u.Name == _item.Unique))?.Zh;
			if (text3 != null && text3.Length > 0)
			{
				PreviewTitle.Children.Add(Title(text3));
			}
		}
		PreviewTitle.Children.Add(Title(ItemName()));
		Line(ClassName(_base.Class));
		if (_item.Quality > 0)
		{
			Line(L.Text("Quality: +{0}%", new object[1] { _item.Quality }), Theme.Brush("Shell.Text"));
		}
		Separator();
		if (GemMode)
		{
			Line(L.Text("level {0}", new object[1] { _item.GemLevel ?? 20 }), Theme.Brush("Shell.Text"));
		}
		else
		{
			Line(L.Text("Item Level: {0}", new object[1] { _item.ItemLevel }), Theme.Brush("Shell.Text"));
		}
		string[] names = new string[3]
		{
			L.Text("Str", Array.Empty<object>()),
			L.Text("Dex", Array.Empty<object>()),
			L.Text("Int", Array.Empty<object>())
		};
		List<string> list = _base.Requirements.Select((int r, int i) => (r > 0) ? $"{names[i]} {r}" : null).OfType<string>().ToList();
		if (list.Count > 0)
		{
			Line(L.Text("Requires {0}", new object[1] { string.Join(", ", list) }));
		}
		if (_base.Sockets > 0)
		{
			string sockets = _item.Sockets;
			if (sockets != null)
			{
				(List<char>, List<int>)? tuple = ParseSockets(sockets, out error);
				if (tuple.HasValue)
				{
					var (list2, groups) = tuple.GetValueOrDefault();
					if (list2.Count > 0)
					{
						PreviewBody.Children.Add(new Border
						{
							Margin = new Thickness(0.0, 6.0, 0.0, 2.0),
							HorizontalAlignment = HorizontalAlignment.Center,
							Child = SocketView(list2, groups, 16.0)
						});
						goto IL_0518;
					}
				}
			}
			if (_item.Sockets == null)
			{
				Line(L.Text("Sockets: as a new item gets them", Array.Empty<object>()), null, center: true, 11.5);
			}
		}
		goto IL_0518;
		IL_0518:
		List<CraftedMod> list3 = _item.Mods.Where((CraftedMod m) => m.Section == "enchant").ToList();
		List<CraftedMod> list4 = _item.Mods.Where(delegate(CraftedMod m)
		{
			bool flag;
			switch (m.Section)
			{
			case "explicit":
			case "enchant":
			case "random":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			return !flag;
		}).ToList();
		List<CraftedMod> list5 = _item.Mods.Where(delegate(CraftedMod m)
		{
			string section = m.Section;
			return (section == "explicit" || section == "random") ? true : false;
		}).ToList();
		if (list3.Count > 0)
		{
			Separator();
			foreach (string item in from l in (from m in list3
					select (_catalog.Mods.GetValueOrDefault(m.Id), m: m) into p
					where (object)p.Item1 != null
					select p).SelectMany<(CraftMod, CraftedMod), string>(((CraftMod, CraftedMod m) p) => ModLine(p.m, p.Item1).Split('\n')).ToList()
				orderby l.StartsWith("Added Small Passive Skills grant:", StringComparison.Ordinal)
				select l)
			{
				Line(item, GameColour("mod"));
			}
		}
		if (list4.Count > 0)
		{
			Separator();
			Mods(list4);
		}
		if (list5.Count > 0)
		{
			Separator();
			Mods(list5);
		}
		if (GemMode)
		{
			int? gemSupport = _item.GemSupport;
			if (gemSupport.HasValue)
			{
				int imbuedIndex = gemSupport.GetValueOrDefault();
				CraftGem craftGem = _catalog.Gems.FirstOrDefault((CraftGem g) => g.SupportIndex == imbuedIndex);
				if ((object)craftGem != null && !_item.Mods.Any((CraftedMod m) => m.Id.StartsWith("UniqueTreeWeaponTreeSupport", StringComparison.Ordinal)))
				{
					Separator();
					Line(L.Text("Supported by Level {0} {1}", new object[2] { 1, craftGem.LineName }), GameColour("mod"));
				}
			}
		}
		List<CraftedCrucibleNode> crucible = _item.Crucible;
		if (crucible != null && crucible.Count > 0)
		{
			Separator();
			Line(L.Text("Crucible Weapon Tree", Array.Empty<object>()), GameColour("unique"), center: true, 12.0);
			foreach (CraftedCrucibleNode item2 in _item.Crucible)
			{
				CraftMod valueOrDefault = _catalog.Mods.GetValueOrDefault(item2.Id);
				if ((object)valueOrDefault == null)
				{
					continue;
				}
				foreach (string item3 in _display?.Lines(valueOrDefault, item2.Values) ?? Array.Empty<string>())
				{
					Line(item3, GameColour("mod"));
				}
			}
		}
		List<(string, Brush)> list6 = new List<(string, Brush)>();
		foreach (string item4 in Influences.Where(_item.States.Contains))
		{
			list6.Add((L.Text("{0} Item", new object[1] { StateName(item4) }), Theme.Brush("Shell.Text")));
		}
		foreach (string item5 in new string[2] { "searing", "eater" }.Where((string text5) => _item.States.Contains(text5) || HasEldritch((text5 == "searing") ? 28 : 29)))
		{
			list6.Add((L.Text("{0} Item", new object[1] { StateName(item5) }), Theme.Brush("Shell.Text")));
		}
		if (_item.States.Contains("split"))
		{
			list6.Add((L.Text("Split", Array.Empty<object>()), Theme.Brush("Shell.Text")));
		}
		if (_item.States.Contains("synthesised"))
		{
			list6.Add((L.Text("Synthesised Item", Array.Empty<object>()), Theme.Brush("Shell.Text")));
		}
		if (_item.States.Contains("mirrored"))
		{
			list6.Add((L.Text("Mirrored", Array.Empty<object>()), Theme.Brush("Shell.Text")));
		}
		if (_item.States.Contains("corrupted"))
		{
			list6.Add((L.Text("Corrupted", Array.Empty<object>()), GameColour("corrupted")));
		}
		if (_item.Relic)
		{
			list6.Add((L.Text("Relic (gilded)", Array.Empty<object>()), GameColour("unique")));
		}
		if (list6.Count <= 0)
		{
			return;
		}
		Separator();
		foreach (var (text4, brush) in list6)
		{
			Line(text4, brush);
		}
		void Line(string text5, Brush? brush2 = null, bool center = true, double size = 13.0)
		{
			PreviewBody.Children.Add(new TextBlock
			{
				Text = text5,
				Foreground = (brush2 ?? Theme.Brush("Shell.TextSecondary")),
				FontSize = size,
				TextWrapping = TextWrapping.Wrap,
				TextAlignment = (center ? TextAlignment.Center : TextAlignment.Left),
				Margin = new Thickness(0.0, 1.0, 0.0, 1.0)
			});
		}
		void Mods(IEnumerable<CraftedMod> enumerable)
		{
			foreach (CraftedMod item6 in enumerable)
			{
				CraftMod valueOrDefault2 = _catalog.Mods.GetValueOrDefault(item6.Id);
				if ((object)valueOrDefault2 != null)
				{
					string[] array = ModLine(item6, valueOrDefault2).Split('\n');
					foreach (string text5 in array)
					{
						Line(text5, GameColour((valueOrDefault2.Domain == 9) ? "crafted" : "mod"));
					}
				}
			}
		}
		void Separator()
		{
			if (PreviewBody.Children.Count != 0)
			{
				UIElementCollection children = PreviewBody.Children;
				if (!(children[children.Count - 1] is Rectangle))
				{
					PreviewBody.Children.Add(new Rectangle
					{
						Height = 1.0,
						Margin = new Thickness(24.0, 6.0, 24.0, 6.0),
						Fill = Tint(rarity, 120)
					});
				}
			}
		}
		TextBlock Title(string text5)
		{
			return new TextBlock
			{
				Text = text5,
				Foreground = rarity,
				FontSize = 16.0,
				FontWeight = FontWeights.SemiBold,
				TextAlignment = TextAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center
			};
		}
	}

	private void ShowSaved()
	{
		string search = SavedSearch?.Text.Trim() ?? "";
		List<SavedRow> list = (from r in _saved.OrderByDescending((CraftedItem i) => i.Saved).Select(delegate(CraftedItem i)
			{
				//IL_0107: Unknown result type (might be due to invalid IL or missing references)
				CraftBase craftBase = _catalog?.Bases.FirstOrDefault((CraftBase x) => x.Id == i.Base);
				string text = (((object)craftBase == null) ? i.Base : BaseName(craftBase));
				string name = ((i.Label.Length > 0) ? i.Label : text);
				string detail = string.Join(" · ", new string[4]
				{
					text,
					RarityName(i.Rarity),
					L.Text("{0} modifiers", new object[1] { i.Mods.Count }),
					i.Saved.ToLocalTime().ToString("g", L.Current.Culture)
				});
				return new SavedRow(i, (PackIconKind)(((object)craftBase == null) ? 387 : ((int)IconOf(craftBase.Class))), name, detail, GameColour((i.Rarity == "normal") ? "normal" : i.Rarity));
			})
			where search.Length == 0 || r.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || r.Detail.Contains(search, StringComparison.OrdinalIgnoreCase)
			select r).ToList();
		_updating = true;
		SavedList.ItemsSource = list;
		SavedList.SelectedItem = list.FirstOrDefault((SavedRow r) => r.Item.Key == _item.Key);
		_updating = false;
		SavedEmpty.Visibility = ((_saved.Count != 0) ? Visibility.Collapsed : Visibility.Visible);
		ShowSavedButtons();
	}

	private void ShowSavedButtons()
	{
		DuplicateButton.IsEnabled = SavedList.SelectedItems.Count == 1;
		DeleteButton.IsEnabled = SavedList.SelectedItems.Count > 0;
	}

	private static string RarityName(string rarity)
	{
		if (!(rarity == "magic"))
		{
			if (rarity == "rare")
			{
				return L.Text("Rare", Array.Empty<object>());
			}
			return L.Text("Normal", Array.Empty<object>());
		}
		return L.Text("Magic", Array.Empty<object>());
	}

	private void SavedSearchChanged(object sender, TextChangedEventArgs e)
	{
		ShowSaved();
	}

	private void LabelChanged(object sender, TextChangedEventArgs e)
	{
		if (!_updating)
		{
			_item.Label = LabelBox.Text;
		}
	}

	private void SavedChosen(object sender, SelectionChangedEventArgs e)
	{
		ShowSavedButtons();
		if (!_updating && SavedList.SelectedItems.Count == 1 && SavedList.SelectedItem is SavedRow savedRow && _catalog != null)
		{
			Open(savedRow.Item.Copy());
		}
	}

	private void Open(CraftedItem item)
	{
		_item = item;
		_base = _catalog?.Bases.FirstOrDefault((CraftBase b) => b.Id == item.Base);
		if ((object)_base == null && item.Base.Length > 0)
		{
			Status(L.Text("This Gateway has no base {0}", new object[1] { item.Base }), error: true);
		}
		ShowBases();
		ShowModKinds();
		ShowItem();
	}

	private void NewItem(object sender, RoutedEventArgs e)
	{
		Open(new CraftedItem
		{
			Rarity = _item.Rarity,
			ItemLevel = _item.ItemLevel
		});
		BasesPage.IsChecked = true;
	}

	private void ImportItem(object sender, RoutedEventArgs e)
	{
		if (_catalog == null)
		{
			return;
		}
		string text = "";
		try
		{
			if (Clipboard.ContainsText())
			{
				string text2 = Clipboard.GetText();
				if (text2 != null && text2.Contains("Rarity:", StringComparison.OrdinalIgnoreCase))
				{
					text = text2;
				}
			}
		}
		catch (ExternalException)
		{
		}
		ItemImportWindow itemImportWindow = new ItemImportWindow(this, _catalog, text);
		if (itemImportWindow.ShowDialog() == true)
		{
			ImportedItem imported = itemImportWindow.Imported;
			if ((object)imported != null)
			{
				Open(imported.Item);
				int count = imported.Unmatched.Count;
				Status((count == 0) ? L.Text("Imported {0} with {1} modifiers. Save keeps it in the list.", new object[2]
				{
					imported.Name,
					imported.Item.Mods.Count
				}) : L.Text("Imported {0} with {1} modifiers; {2} lines were left out. Save keeps it in the list.", new object[3]
				{
					imported.Name,
					imported.Item.Mods.Count,
					count
				}));
			}
		}
	}

	private void WindowKeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Invalid comparison between Unknown and I4
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Invalid comparison between Unknown and I4
		bool flag = (int)e.Key != 65 || (int)Keyboard.Modifiers != 2;
		if (!flag)
		{
			object originalSource = e.OriginalSource;
			bool flag2 = ((originalSource is TextBoxBase || originalSource is ComboBox) ? true : false);
			flag = flag2;
		}
		if (!flag)
		{
			ImportItem(sender, e);
			e.Handled = true;
		}
	}

	private void ResetCrafter(object sender, RoutedEventArgs e)
	{
		CraftedItem craftedItem = _saved.FirstOrDefault((CraftedItem i) => i.Key == _item.Key);
		if ((object)_base == null || (craftedItem != null && !(craftedItem.Spec() != _item.Spec()) && !(craftedItem.Label != _item.Label)) || Dialog.Ask(this, DialogKind.Warning, L.Text("Reset the crafter", Array.Empty<object>()), L.Text("Start over with an empty item? The changes to this one are not saved.", Array.Empty<object>()), L.Text("Reset", Array.Empty<object>()), null, null, cancelByDefault: true))
		{
			_class = null;
			TextBox baseSearch = BaseSearch;
			TextBox modSearch = ModSearch;
			string text = (SavedSearch.Text = "");
			string text3 = (modSearch.Text = text);
			baseSearch.Text = text3;
			BestTiers.IsChecked = true;
			AnyLevel.IsChecked = false;
			ModKind.SelectedIndex = 0;
			SavedList.UnselectAll();
			Open(new CraftedItem());
			ShowClasses();
			BasesPage.IsChecked = true;
			Status(L.Text("The crafter is reset: choose a base.", Array.Empty<object>()));
		}
	}

	private void DuplicateItem(object sender, RoutedEventArgs e)
	{
		if (SavedList.SelectedItem is SavedRow savedRow)
		{
			CraftedItem craftedItem = savedRow.Item.Copy();
			craftedItem.Key = Guid.NewGuid().ToString("N");
			craftedItem.Label = ((craftedItem.Label.Length > 0) ? L.Text("{0} (copy)", new object[1] { craftedItem.Label }) : "");
			craftedItem.Saved = DateTime.UtcNow;
			_saved.Add(craftedItem);
			Persist();
			Open(craftedItem.Copy());
			ShowSaved();
		}
	}

	private void DeleteItem(object sender, RoutedEventArgs e)
	{
		List<SavedRow> list = new List<SavedRow>();
		list.AddRange(SavedList.SelectedItems.OfType<SavedRow>());
		Delete(new List<SavedRow>(list));
	}

	private void DeleteRowClicked(object sender, RoutedEventArgs e)
	{
		if (((FrameworkElement)sender).Tag is SavedRow item)
		{
			Delete(new List<SavedRow> { item });
		}
	}

	private void SavedListKeyDown(object sender, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Invalid comparison between Unknown and I4
		if ((int)e.Key == 32 && SavedList.SelectedItems.Count != 0)
		{
			DeleteItem(sender, e);
			e.Handled = true;
		}
	}

	private void Delete(IReadOnlyList<SavedRow> rows)
	{
		if (rows.Count == 0)
		{
			return;
		}
		string message = ((rows.Count == 1) ? L.Text("Delete {0} from the saved items?", new object[1] { rows[0].Name }) : L.Text("Delete {0} saved items?", new object[1] { rows.Count }));
		if (!Dialog.Ask(this, DialogKind.Warning, L.Text("Delete saved item", Array.Empty<object>()), message, L.Text("Delete", Array.Empty<object>()), null, null, cancelByDefault: true))
		{
			return;
		}
		HashSet<string> keys = rows.Select((SavedRow r) => r.Item.Key).ToHashSet<string>(StringComparer.Ordinal);
		_saved.RemoveAll((CraftedItem i) => keys.Contains(i.Key));
		if (!Persist())
		{
			_saved = CraftedItems.Load();
			ShowSaved();
			return;
		}
		if (keys.Contains(_item.Key))
		{
			_item.Key = Guid.NewGuid().ToString("N");
		}
		ShowSaved();
		Status((rows.Count == 1) ? L.Text("Deleted {0}", new object[1] { rows[0].Name }) : L.Text("Deleted {0} saved items", new object[1] { rows.Count }));
	}

	private void SaveItem(object sender, RoutedEventArgs e)
	{
		if ((object)_base != null)
		{
			_item.Label = LabelBox.Text.Trim();
			_item.Saved = DateTime.UtcNow;
			int num = _saved.FindIndex((CraftedItem i) => i.Key == _item.Key);
			if (num >= 0)
			{
				_saved[num] = _item.Copy();
			}
			else
			{
				_saved.Add(_item.Copy());
			}
			if (Persist())
			{
				ShowSaved();
				Status(L.Text("Saved {0}", new object[1] { (_item.Label.Length > 0) ? _item.Label : BaseName(_base) }));
			}
		}
	}

	private bool Persist()
	{
		try
		{
			CraftedItems.Save(_saved);
			return true;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Status(L.Text("The saved items could not be written: {0}", new object[1] { ex.Message }), error: true);
			return false;
		}
	}

	private IReadOnlyList<CrucibleExtraNode>? CrucibleExtras()
	{
		if (!CrucibleCapable || _item.Crucible.Count <= 0)
		{
			return null;
		}
		return RandomCrucibleNodes();
	}

	private string Command()
	{
		return "/item_give " + _item.Spec(CrucibleExtras());
	}

	private void CopyCommand(object sender, RoutedEventArgs e)
	{
		if ((object)_base == null)
		{
			return;
		}
		try
		{
			string text = Command();
			Clipboard.SetText(text);
			if (text.Length > 175)
			{
				Status(L.Text("The command is on the clipboard, but it is {0} characters and the game's chat box takes {1}. Use Give item instead.", new object[2] { text.Length, 175 }), error: true);
			}
			else
			{
				Status(L.Text("The command is on the clipboard.", Array.Empty<object>()));
			}
		}
		catch (ExternalException ex)
		{
			Status(ex.Message, error: true);
		}
	}

	private async void GiveItem(object sender, RoutedEventArgs e)
	{
		if ((object)_base != null)
		{
			if (!ParseSockets(_item.Sockets, out string error).HasValue)
			{
				Status(error, error: true);
				return;
			}
			await GiveSpec(_item, L.Text("Giving {0} …", new object[1] { ItemName() }));
		}
	}

	private async Task GiveSpec(CraftedItem spec, string progress)
	{
		GiveButton.IsEnabled = false;
		Status(progress);
		try
		{
			string currentDirectory = Environment.CurrentDirectory;
			if (!WaypointToolsMod.Loaded(currentDirectory, "item_give", (Func<int, bool>)null))
			{
				await OfferWaypointTools(currentDirectory);
				return;
			}
			string text = ((spec == _item) ? spec.Spec(CrucibleExtras()) : spec.Spec());
			ToolsReply val = await WaypointToolsMod.GiveItemAsync(currentDirectory, text, (string)null, TimeSpan.FromSeconds(35L), default(CancellationToken));
			Status(val.Message, !val.Ok);
			_shared?.Logs.Write($"item crafter: {"waypoint-tools"} item_give {spec.Base}: {val.Message}", (!val.Ok) ? Severity.Error : Severity.Info);
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is TimeoutException || ex is IOException || ex is JsonException || ex is UnauthorizedAccessException || ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidDataException) ? 1 : 0) != 0)
		{
			Status(ex.Message, error: true);
		}
		finally
		{
			GiveButton.IsEnabled = (object)_base != null;
		}
	}

	private async Task OfferWaypointTools(string root)
	{
		if (WaypointToolsMod.Installed(root))
		{
			Status(L.Text("Give item uses the Waypoint Tools mod, and no running game has it loaded. Play, turn it on in Mods if it is off, enter an area with a character, then give the item again.", Array.Empty<object>()), error: true);
			return;
		}
		if (!Dialog.Ask(this, DialogKind.Question, L.Text("Install Waypoint Tools?", Array.Empty<object>()), L.Text("Give item needs the Waypoint Tools mod: it gives the item to the character in game. Install it from the official mods?", Array.Empty<object>()), L.Text("Install", Array.Empty<object>()), L.Text("Not now", Array.Empty<object>())))
		{
			Status(L.Text("Give item needs the Waypoint Tools mod.", Array.Empty<object>()), error: true);
			return;
		}
		if (_shared == null)
		{
			Status(L.Text("Give item needs the Waypoint Tools mod: install it from Waypoint's Browse panel (or use the Copy command).", Array.Empty<object>()), error: true);
			return;
		}
		Status(L.Text("Installing Waypoint Tools …", Array.Empty<object>()));
		ModBrowser browser = new ModBrowser(_shared);
		await browser.ReadAsync(ModSource.Official, again: true);
		RuntimeSnapshot latest = _shared.Workspace.Latest;
		ModEntry[] installed = ((latest != null) ? ModCatalog.Read(latest) : Array.Empty<ModEntry>());
		BrowseItem item = browser.Items(ModSource.Official, installed).FirstOrDefault((BrowseItem i) => i.Listing.Id == "waypoint-tools");
		if ((object)item == null)
		{
			ItemCrafterWindow itemCrafterWindow = this;
			string text = browser.Error(ModSource.Official);
			itemCrafterWindow.Status((text != null) ? L.Text("The official mods could not be read: {0}", new object[1] { text }) : L.Text("The official mods do not list Waypoint Tools yet.", Array.Empty<object>()), error: true);
			return;
		}
		if (item.NeedsBuild)
		{
			string text2 = ModBrowser.CannotInstallSource();
			if (text2 != null)
			{
				Status(text2, error: true);
				return;
			}
		}
		if (item.Incompatible && !Dialog.Ask(this, DialogKind.Warning, item.Title, ModBrowser.IncompatibleQuestion(), L.Text("Install", Array.Empty<object>()), L.Text("Cancel", Array.Empty<object>())))
		{
			Status(L.Text("Give item needs the Waypoint Tools mod.", Array.Empty<object>()), error: true);
			return;
		}
		BridgeResult val = await browser.InstallAsync(item);
		Status((val == null || !val.Ok) ? L.Text("Waypoint Tools was not installed: Logs has why.", Array.Empty<object>()) : (item.NeedsBuild ? L.Text("Waypoint Tools is installed from source: it is built when the servers start next, or with Build mod in Mods. Then enter an area with a character and give the item again.", Array.Empty<object>()) : L.Text("Waypoint Tools is installed. A running game loads it within a second: enter an area with a character, then give the item again.", Array.Empty<object>())), val == null || !val.Ok);
	}

	private void Status(string text, bool error = false)
	{
		StatusText.Text = text;
		StatusText.ToolTip = text;
		StatusText.Foreground = Theme.Brush(error ? "Shell.Error" : "Shell.TextSecondary");
		StatusIcon.Kind = (PackIconKind)(error ? 196 : 3988);
		((Control)(object)StatusIcon).Foreground = StatusText.Foreground;
	}

	static ItemCrafterWindow()
	{
		List<string> list = new List<string>();
		list.Add("corrupted");
		list.Add("mirrored");
		list.Add("split");
		list.Add("synthesised");
		list.AddRange(Influences);
		list.Add("searing");
		list.Add("eater");
		States = list.ToArray();
		CrucibleClasses = new HashSet<string>
		{
			"Bow", "Claw", "Dagger", "Rune Dagger", "Wand", "Sceptre", "One Hand Sword", "Thrusting One Hand Sword", "One Hand Axe", "One Hand Mace",
			"Two Hand Sword", "Two Hand Axe", "Two Hand Mace", "Staff", "Warstaff", "Fishing Rod", "FishingRod", "Shield"
		};
		GiveClassOrder = new string[11]
		{
			"StackableCurrency", "DelveStackableSocketableCurrency", "Incubator", "MapFragment", "MiscMapItem", "Essence", "LabyrinthTrinket", "LabyrinthMapItem", "Leaguestone", "MemoryLine",
			"Currency"
		};
		ClassOrder = new string[30]
		{
			"Ring", "Amulet", "Belt", "Helmet", "Body Armour", "Gloves", "Boots", "Shield", "Quiver", "One Hand Sword",
			"Thrusting One Hand Sword", "Two Hand Sword", "One Hand Axe", "Two Hand Axe", "One Hand Mace", "Two Hand Mace", "Sceptre", "Dagger", "Rune Dagger", "Claw",
			"Bow", "Wand", "Staff", "Warstaff", "LifeFlask", "ManaFlask", "HybridFlask", "UtilityFlask", "Jewel", "AbyssJewel"
		};
		AffixExtPools = new string[12]
		{
			"master", "essence", "perfect_essence", "warbands", "infamous", "veiled", "sentinel", "bestiary", "incursion", "delve",
			"haunted", "rotmother"
		};
	}
}
