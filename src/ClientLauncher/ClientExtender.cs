namespace LocalExile.ClientTool;

/// <summary>
/// 客户端扩展（LECE）的落地。玩家机上没有启动器、也没有服务端目录，扩展只能随客户端包一起分发：
/// <c>LECE\</c> 里放完整的一份（<c>version.txt</c>、<c>version.dll</c>、<c>LocalExile.ClientHost.dll</c>、
/// <c>nativemods-host\</c>），与 <c>Game.patched.exe</c> 同目录的那三件是它的副本。
///
/// 装好一次之后正常启动不写任何文件：重的那个是 87 MB 的托管运行时，每次启动都铺一遍既慢又会撞上正开着的游戏。
/// 只有三种情况会动手 —— 缺件（重装客户端、杀软删了 dll）、<c>version.txt</c> 变了一个新包、或版本戳丢了。
/// 装不上也不拦着进游戏：扩展只关系客户端模组的界面，服务端玩法一点不受影响。
/// </summary>
static class ClientExtender
{
    /// <summary>随包分发的那一份，放在游戏目录里。</summary>
    public const string PackageFolder = "LECE";
    const string VersionFile = "version.txt";
    const string Proxy = "version.dll";
    const string Shim = "LocalExile.ClientHost.dll";
    const string Host = "nativemods-host";
    /// <summary>铺好之后写在游戏目录里的版本戳：和 <c>LECE\version.txt</c> 一样才算就绪。</summary>
    const string Stamp = ".lece-version";
    /// <summary>出问题时留在这里，玩家看不见，服主看得到。</summary>
    const string LogFile = "install.log";

    public enum Outcome
    {
        /// <summary>这个客户端包里没有扩展（或服主决定不分发）：什么都不做，也不提示。</summary>
        Absent,
        /// <summary>已经在位，版本也对得上：一个文件都没写。</summary>
        Ready,
        /// <summary>刚补上的。</summary>
        Installed,
        /// <summary>试过了没成功（文件被占用、被拦、包不完整）：游戏照常启动。</summary>
        Failed,
    }

    /// <param name="clientDir">游戏目录：<c>Game.patched.exe</c> 所在的那一层。</param>
    /// <param name="now">日志里的时间，只在测试里给。</param>
    public static (Outcome Outcome, string Message) Ensure(string clientDir, DateTimeOffset? now = null)
    {
        string package = Path.Combine(clientDir, PackageFolder);
        if (!Directory.Exists(package)) return (Outcome.Absent, "");

        string? version = ReadVersion(package);
        if (version is null)
            return Fail(clientDir, "包里的 version.txt 读不出来，扩展没有装。", now);

        try
        {
            string stampPath = Path.Combine(clientDir, Stamp);
            string? stamp = File.Exists(stampPath) ? File.ReadAllText(stampPath).Trim() : null;
            string hostTarget = Path.Combine(clientDir, Host);
            bool present = File.Exists(Path.Combine(clientDir, Proxy))
                && File.Exists(Path.Combine(clientDir, Shim))
                && HostIsWhole(Path.Combine(package, Host), hostTarget);

            if (present && string.Equals(stamp, version, StringComparison.OrdinalIgnoreCase))
                return (Outcome.Ready, "");

            // 版本变了就把旧的运行时整个换掉：新旧程序集混在一起时会加载到对方那一份。缺件也得换，
            // 否则补完之后留着的是上一版多出来的文件，文件数对不上，每次启动都要再补一遍。
            // 删不掉（游戏开着、杀软锁着）不算失败：下面照旧覆盖，缺的那几个文件下次启动再补。
            if (!string.Equals(stamp, version, StringComparison.OrdinalIgnoreCase) && Directory.Exists(hostTarget))
            {
                try { Directory.Delete(hostTarget, recursive: true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }

            CopyOne(package, clientDir, Proxy);
            CopyOne(package, clientDir, Shim);
            CopyHost(Path.Combine(package, Host), hostTarget);
            File.WriteAllText(stampPath, version);

            Log(clientDir, $"已铺好客户端扩展 {version}。", now);
            return (Outcome.Installed, version);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            return Fail(clientDir, $"客户端扩展没有装上：{e.Message}", now);
        }
    }

    /// <summary>包里写的版本；没有版本文件就是 null（这一份不完整，不铺）。</summary>
    public static string? ReadVersion(string package)
    {
        try
        {
            string path = Path.Combine(package, VersionFile);
            if (!File.Exists(path)) return null;
            string text = File.ReadAllText(path).Trim();
            return text.Length == 0 ? null : text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static void CopyOne(string package, string target, string name)
    {
        string source = Path.Combine(package, name);
        if (!File.Exists(source)) throw new IOException($"{PackageFolder}\\{name} 不在包里");
        File.Copy(source, Path.Combine(target, name), overwrite: true);
    }

    /// <summary>宿主运行时是不是整份都在：数文件，不点名 —— 缺的那一个可能是只在启动时才报错的程序集，也可能是
    /// <c>addresses\3.29.3d.json</c>。包里有几个文件，磁盘上就该有几个。</summary>
    static bool HostIsWhole(string packageHost, string targetHost)
    {
        try
        {
            if (!Directory.Exists(packageHost) || !Directory.Exists(targetHost)) return false;
            return Directory.EnumerateFiles(packageHost, "*", SearchOption.AllDirectories).Count()
                == Directory.EnumerateFiles(targetHost, "*", SearchOption.AllDirectories).Count();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The managed runtime, whole: a missing assembly is a start-up failure the player only sees as a game that
    /// will not open, so a copy that is short of a file is worse than none. Only what is missing or a different size
    /// is written, so a repair after a virus scanner ate one dll does not rewrite 87 MB.</summary>
    static void CopyHost(string source, string target)
    {
        if (!Directory.Exists(source)) throw new IOException($"{PackageFolder}\\{Host} 不在包里");
        Directory.CreateDirectory(target);
        foreach (string folder in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, folder)));
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string destination = Path.Combine(target, Path.GetRelativePath(source, file));
            if (File.Exists(destination) && new FileInfo(destination).Length == new FileInfo(file).Length) continue;
            File.Copy(file, destination, overwrite: true);
        }
    }

    static (Outcome, string) Fail(string clientDir, string message, DateTimeOffset? now)
    {
        Log(clientDir, message, now);
        return (Outcome.Failed, message);
    }

    /// <summary>One line per attempt in <c>LECE\install.log</c>, capped: a log that grows without end in a game folder is
    /// its own problem.</summary>
    static void Log(string clientDir, string message, DateTimeOffset? now)
    {
        try
        {
            string path = Path.Combine(clientDir, PackageFolder, LogFile);
            if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024)
            {
                string[] tail = File.ReadAllLines(path);
                File.WriteAllLines(path, tail[^200..]);
            }
            File.AppendAllText(path, $"{now ?? DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}  {message}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A folder that cannot take a log line has nothing more to say; the game still starts.
        }
    }
}
