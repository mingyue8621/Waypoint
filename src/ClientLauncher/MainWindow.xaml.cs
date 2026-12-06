using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace LocalExile.ClientTool;

/// <summary>
/// 流放之路登录器.exe: two buttons and nothing else — **进入游戏** starts the client, **注册账号** opens a window that
/// makes an account on the server.
///
/// The server comes from <c>server.json</c> beside this executable (<c>{"server": "203.0.113.7"}</c>, every field
/// optional); without the file it is this machine, which is the host's own copy:
/// <list type="bullet">
///   <item><b>Local</b> (127.0.0.1): when the servers are not up, **进入游戏** starts <c>LocalExile.exe</c> — hidden, so no
///         console window pops up — which prepares the client and the data, starts Patch, Auth and the Gateway, then the
///         client; the window's status line follows it through the patch port and the client's process.</item>
///   <item><b>Remote</b> (an address): the copy handed to players, who have only the client. It probes the server's patch
///         port, then starts <c>Client\Game.patched.exe --patching-server &lt;server&gt;:&lt;port&gt;</c> and touches
///         nothing else — no LocalExile.exe, no data folder.</item>
/// </list>
/// Accounts are made on the server either way (<see cref="AccountApi"/>), so the same window works on both sides.
/// Closing the game is the game's own business, so there is no button for it here.
/// </summary>
public partial class MainWindow : Window
{
    const string ClientFolder = "Client";
    const string ClientExe = "Game.patched.exe";

    readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(1.5) };
    // 只看服务端在不在：底栏那颗点要跟着它变色，和启动了游戏之后的 _poll 无关。
    readonly DispatcherTimer _serverPoll = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly ServerTarget _server;
    string? _entry;
    bool _busy;
    // The client's process was seen: the launcher is put away until that process ends.
    bool _watchingGame;
    // What the install says about itself: the change log beside this executable, and the mods and modules of the server.
    IReadOnlyList<ReleaseNote> _notes = [];
    string? _notesPath;
    IReadOnlyList<ModFact> _mods = [];
    IReadOnlyList<ModuleFact> _modules = [];

    public MainWindow()
    {
        InitializeComponent();
        _entry = FindEntry();
        _server = ServerTarget.Load(_entry is { } found ? PatchPort(Path.GetDirectoryName(found)!) : DefaultPatchPort());
        _poll.Tick += (_, _) => Poll();
        LoadArtwork();
        LoadFacts();
        RecordClientFolder();
        // 底栏那颗点：服务端一开一关就跟着变，不等玩家点开始游戏。
        _serverPoll.Tick += (_, _) => ShowServerState();
        _serverPoll.Start();
        ShowServerState();
        Loaded += (_, _) =>
        {
            if (!_server.IsLocal) StatusText.Text = "进入游戏会连接服务器；登录在游戏窗口里完成。";
        };
    }

    /// <summary>
    /// 底栏那颗点与它旁边的字：服务端在跑（网关的 6112 在监听）是绿的，没开是灰的。远程服务器的
    /// 地址是别人那边的，这里不探测，按可用显示。
    /// </summary>
    void ShowServerState()
    {
        bool up = !_server.IsLocal || Listening(6112);
        ServerDot.Fill = (System.Windows.Media.Brush)FindResource(up ? "Good" : "Muted");
        ServerLabel.Text = up ? "服务器运行中" : "服务器未启动";
        ServerDot.ToolTip = up ? "服务器运行中" : "服务器未启动";
        // 服务端没开就把「开始游戏」灰掉：点了也进不去，玩家只会以为卡住。远程副本不探测，恒为可点。
        PlayButton.IsEnabled = up && !_busy;
        PlayButton.ToolTip = up ? null : "服务器暂时没有开启，请稍后再试。";
    }

    /// <summary>
    /// The key art and the banner, from <c>Art\hero.png</c> and <c>Art\banner.png</c> beside this executable (a .jpg works
    /// too): the window's own gradients show while a file is missing, so a copy without artwork still looks finished.
    /// </summary>
    void LoadArtwork()
    {
        if (ArtImage("hero") is { } hero) HeroImage.Source = hero;
        if (ArtImage("banner") is { } banner) BannerImage.Source = banner;
    }

    /// <summary><c>Art\&lt;name&gt;.png|.jpg|.jpeg</c> beside this executable (or in a folder above it); null when none reads.</summary>
    System.Windows.Media.ImageSource? ArtImage(string name)
    {
        foreach (string dir in Candidates())
            foreach (string extension in new[] { ".png", ".jpg", ".jpeg" })
            {
                string path = Path.Combine(dir, "Art", name + extension);
                if (!File.Exists(path)) continue;
                try
                {
                    var image = new System.Windows.Media.Imaging.BitmapImage();
                    image.BeginInit();
                    image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    image.UriSource = new Uri(path);
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
                catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or ArgumentException)
                {
                    return null;
                }
            }
        return null;
    }

    /// <summary>The release's own entry point: beside this executable, or in a folder above it (the host's copy only).</summary>
    static string? FindEntry()
    {
        foreach (string dir in Candidates())
        {
            string path = Path.Combine(dir, "LocalExile.exe");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    static IEnumerable<string> Candidates()
    {
        // A launcher kept inside the client folder still reads the server's mods, modules and change log: server.json's
        // "install" names that folder.
        if (ConfiguredInstall() is { } install) yield return install;
        yield return AppContext.BaseDirectory;
        yield return Environment.CurrentDirectory;
        for (string? dir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
             !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir)) yield return dir;
    }

    /// <summary>The server's folder when this launcher is not in it: <c>install</c> in server.json beside the launcher,
    /// absolute or relative to it. Null when it names nothing that is there.</summary>
    static string? ConfiguredInstall()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "server.json");
        if (!File.Exists(file)) return null;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            if (!document.RootElement.TryGetProperty("install", out var field)
                || field.ValueKind != System.Text.Json.JsonValueKind.String) return null;
            string named = field.GetString()?.Trim() ?? "";
            if (named.Length == 0) return null;
            string full = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, named));
            return Directory.Exists(full) ? full : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
            or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Tells the server where this launcher runs when it runs beside the game: with <c>Client.Folder = auto</c>
    /// the server then patches and extracts from the client's own folder, so no path is written down in the config and a
    /// copy moved to another drive keeps working.</summary>
    void RecordClientFolder()
    {
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, ClientExe))) return;
        if (ConfiguredInstall() is not { } install) return;
        try
        {
            string data = Path.Combine(install, "data");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "client-folder.txt"), AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The client folder the server itself patches: <c>Client.Folder</c> in Config\localexile.conf beside this
    /// executable, absolute or relative to it. Null when the file names none.</summary>
    static string? ConfiguredClient()
    {
        string conf = Path.Combine(AppContext.BaseDirectory, "Config", "localexile.conf");
        if (!File.Exists(conf)) return null;
        try
        {
            foreach (string line in File.ReadLines(conf))
            {
                string text = line.Trim();
                if (text.Length == 0 || text[0] == '#') continue;
                int equals = text.IndexOf('=');
                if (equals < 0 || !text[..equals].Trim().Equals("Client.Folder", StringComparison.OrdinalIgnoreCase)) continue;
                string value = text[(equals + 1)..].Trim().Trim('"');
                if (value.Length == 0) return null;
                return Path.IsPathRooted(value) ? value : Path.Combine(AppContext.BaseDirectory, value);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>The played client: the folder the server patches first (Client.Folder may keep the client outside the
    /// install), then this launcher's own folder — a player keeps the launcher beside the game it starts, inside the
    /// client folder, where the game is not in a Client\ folder of its own — then a Client\ beside it.</summary>
    string? FindClient()
    {
        if (ConfiguredClient() is { } configured && File.Exists(Path.Combine(configured, ClientExe)))
            return Path.Combine(configured, ClientExe);
        string beside = Path.Combine(AppContext.BaseDirectory, ClientExe);
        if (File.Exists(beside)) return beside;
        foreach (string dir in Candidates())
        {
            string path = Path.Combine(dir, ClientFolder, ClientExe);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    static Process[] ClientProcesses() => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ClientExe));

    static bool Listening(int port)
    {
        try
        {
            return System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties()
                .GetActiveTcpListeners().Any(e => e.Port == port);
        }
        catch (System.Net.NetworkInformation.NetworkInformationException) { return false; }
    }

    /// <summary>Whether a port on the server answers: a launch that cannot reach the patch server would show the official
    /// update screen instead of the game.</summary>
    static async Task<bool> ReachableAsync(string host, int port)
    {
        try
        {
            using var client = new TcpClient();
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await client.ConnectAsync(host, port, stop.Token);
            return true;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException or ArgumentException) { return false; }
    }

    // ---- 公告与各个入口 -------------------------------------------------------------------------------------------

    /// <summary>
    /// Reads what this install says about itself once, when the window opens: <c>更新说明.md</c> beside the executable
    /// (or in a folder above it) and the server's own mods and modules. Every page and every announcement line is built
    /// from these, so shipping a new change log or adding a mod needs no change here.
    /// </summary>
    void LoadFacts()
    {
        _notesPath = UpdateNotes.Locate(Candidates());
        _notes = UpdateNotes.Load(_notesPath);
        _mods = InstallFacts.Mods(Candidates());
        _modules = InstallFacts.Modules(Candidates());
        ShowVersion();
        FillNews();
    }

    /// <summary>
    /// 左上角的版本号：发布版用程序集版本；自己编的（0.0.0）就退回 <c>更新说明.md</c> 里最新的一版，
    /// 玩家报问题时照着念的就是这一串，不必再翻文件夹。
    /// </summary>
    void ShowVersion()
    {
        string version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "";
        if (version is "" or "0.0.0") version = _notes.Count > 0 ? _notes[0].Version : "";
        VersionText.Text = version.Length == 0 ? "" : $"v{version}";
        VersionChip.Visibility = VersionText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>The newest five versions of the change log as rows; a row opens that version.</summary>
    void FillNews()
    {
        NewsList.Children.Clear();
        var recent = _notes.Take(5).ToList();
        NewsEmpty.Visibility = recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NewsList.Visibility = recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        for (int i = 0; i < recent.Count; i++)
        {
            var note = recent[i];
            int position = i + 1;
            var row = new Grid { Height = 24 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            // 行首：这个版本有配图（Art\news-<版本>.png）就放缩略图，没有就用版本号小牌，两种都不会空着。
            var lead = Lead(note.Version);
            Grid.SetColumn(lead, 0);
            row.Children.Add(lead);
            var title = new TextBlock
            {
                Text = note.Summary.Length > 0 ? note.Summary : note.Heading,
                Style = (Style)FindResource("NewsTitle"),
                ToolTip = $"{note.Heading}\n{note.Summary}",
            };
            Grid.SetColumn(title, 1);
            row.Children.Add(title);
            var date = new TextBlock { Text = note.Day, Style = (Style)FindResource("NewsDate") };
            Grid.SetColumn(date, 2);
            row.Children.Add(date);
            var button = new Button { Style = (Style)FindResource("NewsRow"), Content = row };
            button.Click += (_, _) => LauncherPages.Version(this, note, position, _notes.Count);
            NewsList.Children.Add(button);
        }
    }

    /// <summary>一条公告的行首：该版本在 <c>Art</c> 里有配图就用图，否则用版本号小牌。</summary>
    FrameworkElement Lead(string version)
    {
        string safe = string.Concat(version.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (ArtImage("news-" + safe) is { } art)
            return new Border
            {
                Width = 44,
                Height = 24,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true,
                Child = new Image { Source = art, Stretch = Stretch.UniformToFill },
            };
        return new Border
        {
            Style = (Style)FindResource("NewsChip"),
            MinWidth = 56,
            Child = new TextBlock
            {
                Text = version,
                Foreground = (Brush)FindResource("Accent"),
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
    }

    void SeasonClicked(object sender, RoutedEventArgs e) => LauncherPages.Season(this, _mods);

    void CommunityClicked(object sender, RoutedEventArgs e) => LauncherPages.Community(this, _server.Host, _server.IsLocal);

    void ChangeLogClicked(object sender, RoutedEventArgs e) => LauncherPages.ChangeLog(this, _notesPath, _notes.Count);

    /// <summary>A banner tab: it lights up while its page is open, then the row goes back to 赛季特色.</summary>
    void BannerTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button tab) return;
        Highlight(tab);
        try
        {
            switch (tab.Tag as string)
            {
                case "season": LauncherPages.Season(this, _mods); break;
                case "drops": LauncherPages.Drops(this, _mods); break;
                case "bots": LauncherPages.Bots(this, _modules); break;
                case "notes": LauncherPages.ChangeLog(this, _notesPath, _notes.Count); break;
                case "faq": LauncherPages.Faq(this); break;
            }
        }
        finally { Highlight(TabSeason); }
    }

    void Highlight(Button tab)
    {
        foreach (var candidate in new[] { TabSeason, TabDrops, TabBots, TabNotes, TabFaq })
            candidate.Style = (Style)FindResource(candidate == tab ? "BannerTabOn" : "BannerTab");
    }

    void CaptionDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    void MinimizeClicked(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    void CloseClicked(object sender, RoutedEventArgs e) => Close();

    void RegisterClicked(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var dialog = new RegisterWindow(_server) { Owner = this };
        dialog.ShowDialog();
    }

    // ---- the game ----------------------------------------------------------------------------------------------

    async void PlayClicked(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (ClientProcesses().Length > 0) { Tell("游戏已经在运行了。", bad: false); return; }

        string? client = FindClient();
        if (client is null)
        {
            Tell($"没找到游戏本体：请把登录器放在游戏目录里（和 {ClientExe} 并排），再点开始游戏。", bad: true);
            return;
        }
        string clientFolder = Path.GetDirectoryName(client)!;

        _busy = true;
        PlayButton.IsEnabled = false;
        try
        {
            // 客户端扩展（LECE）：随客户端包分发的那一份，铺进游戏目录。它只关系客户端模组的界面，
            // 装不上也照常进游戏；做了什么写在 LECE\install.log 里，不打扰玩家。
            await Task.Run(() => ClientExtender.Ensure(clientFolder));

            if (!_server.IsLocal)
            {
                // A player's copy: nothing of the servers here, only their address.
                Tell("正在连接服务器 …", bad: false);
                if (!await ReachableAsync(_server.Host, _server.PatchPort))
                {
                    Tell("连不上服务器：服务器可能没开，或者地址不对（防火墙、端口转发）。", bad: true);
                    return;
                }
                Start(client, $"--patching-server {_server.Host}:{_server.PatchPort}", clientFolder,
                    "正在启动客户端…", "客户端已启动，登录在游戏窗口里完成。");
                WatchGame();
                return;
            }

            // The host's own copy. LocalExile.exe is optional: a player keeps the launcher inside the client folder, with no
            // server install above it, and a server that is already up needs nothing from Disk but its ports.
            string? install = _entry is { } besideServer ? Path.GetDirectoryName(besideServer) : null;
            if (Listening(6112))
            {
                int patch = install is null ? _server.PatchPort : PatchPort(install);
                if (!Listening(patch))
                {
                    Tell("服务器还没有准备好，请稍后再试。", bad: true);
                    return;
                }
                if (await AccountApi.CountAsync(_server) is 0)
                {
                    Tell("服务器上还没有账号：先点「注册账号」建一个，再进入游戏。", bad: true);
                    return;
                }
                Start(client, $"--patching-server 127.0.0.1:{patch}", clientFolder,
                    "正在启动客户端…", "客户端已启动，登录在游戏窗口里完成。");
                WatchGame();
                return;
            }

            // 服务端没开就不进游戏：以前这里会自己用 LocalExile.exe 把服务端拉起来，玩家点了"开始游戏"只看到
            // 底下一行字、要等一分钟，以为卡死了。现在直接说清楚该先做什么（live 2026-11-13）。
            // 服务端没开就不进游戏：登录器只负责启动游戏，服务端归「流放之路服务端.exe」。
            ShowServerState();
            ServersNotRunning();
        }
        finally
        {
            _busy = false;
            // 回到真实状态：服务端还关着就一直灰着，别这一次请求一结束就又变成可点。
            ShowServerState();
        }
    }

    /// <summary>服务器没开：这是给玩家看的界面，不出现服务端程序的名字或任何运维说法，只说现在进不去、
    /// 什么时候能进（底栏那颗点变绿）。</summary>
    void ServersNotRunning() => Tell("服务器还没有开启，请稍后再试。", bad: true);

    /// <summary>
    /// Follows a launch: the servers coming up (their ports), the client's process, and then that process ending. The
    /// launcher puts itself away once the client is really running and comes back, focused, when the game is closed.
    /// A hidden LocalExile.exe has no console to read, so its milestones are the ports and the game's process.
    /// </summary>
    void Poll()
    {
        if (ClientProcesses().Length > 0)
        {
            if (_watchingGame) return;
            _watchingGame = true;
            // Nothing left to watch for but the exit: a slower poll is enough while the game runs.
            _poll.Interval = TimeSpan.FromSeconds(2);
            Tell("客户端已启动，登录在游戏窗口里完成；游戏关掉后这个窗口会自己回来。", bad: false);
            WindowState = WindowState.Minimized;
            return;
        }
        if (_watchingGame)
        {
            _watchingGame = false;
            _poll.Stop();
            ComeBack();
            return;
        }
        if (Listening(6112)) Tell("服务器已就绪，正在启动客户端…", bad: false);
    }

    /// <summary>Starts watching a launch that was just made: the poll runs until the client appears and then ends.</summary>
    void WatchGame()
    {
        if (_poll.IsEnabled) return;
        _poll.Interval = TimeSpan.FromSeconds(1.5);
        _poll.Start();
    }

    /// <summary>
    /// Back on screen and in front, the way a launcher waiting for its player should be. The game window has just closed,
    /// so nothing else is asking for the focus; a window that was behind it does not always take it on Activate alone.
    /// </summary>
    void ComeBack()
    {
        if (!IsVisible) Show();
        WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        Tell("游戏已关闭。", bad: false);
    }

    /// <summary>Starts an executable of the install, in a folder of its own, and says how it went.</summary>
    void Start(string file, string arguments, string workingDirectory, string status, string done)
    {
        Mouse.OverrideCursor = Cursors.Wait;
        Tell(status, bad: false);
        try
        {
            var start = new ProcessStartInfo(file) { WorkingDirectory = workingDirectory, UseShellExecute = true };
            if (arguments.Length > 0) start.Arguments = arguments;
            Process.Start(start)?.Dispose();
            Tell(done, bad: false);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Tell($"启动失败：{ex.Message}", bad: true);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    /// <summary>
    /// The patch server's TCP port — what <c>--patching-server</c> wants, and the port the client's own update screen
    /// talks to. It is <b>not</b> the web port (8080): giving the client that one leaves it unable to reach the local
    /// patch server, so it asks the official one and opens the official update screen (live 2026-11-08).
    ///
    /// The release's own launcher takes it from <c>Ports.Patch</c> (12995 unless started with a port base): here it is the
    /// base <c>data\stack.json</c> records when a checkout's servers run on another block, else the environment's
    /// <c>Game_PATCH_TCP_PORT</c>, else that 12995.
    /// </summary>
    static int PatchPort(string install)
    {
        if (RecordedPortBase(install) is int recorded && recorded > 0) return recorded;
        return DefaultPatchPort();
    }

    /// <summary>The port a server listens on unless a checkout's data\stack.json says otherwise.</summary>
    static int DefaultPatchPort() =>
        int.TryParse(Environment.GetEnvironmentVariable("Game_PATCH_TCP_PORT"), out int named) && named > 0 ? named : 12995;

    /// <summary>live.ps1's recorded port block (<c>{"portBase": N}</c> in data\stack.json); 0 for the default ports.</summary>
    static int? RecordedPortBase(string install)
    {
        string path = Path.Combine(install, "data", "stack.json");
        if (!File.Exists(path)) return null;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            return document.RootElement.TryGetProperty("portBase", out var basePort) && basePort.TryGetInt32(out int value) ? value : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        { return null; }
    }

    void Tell(string message, bool bad)
    {
        StatusText.Text = message;
        StatusText.Foreground = (Brush)FindResource(bad ? "Bad" : "Muted");
    }
}
