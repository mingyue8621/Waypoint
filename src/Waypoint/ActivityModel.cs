using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Windows.Threading;

namespace Waypoint;

/// <summary>
/// What a run of LocalExile.exe is doing: the steps it reported, its output, and how long it has been at it. One instance is
/// shared by every page that shows it (a release's install page and the servers-only Control section), each with its own
/// <see cref="ActivityView"/>: a control can sit in one place at a time, the run is the same run.
/// </summary>
sealed class ActivityModel : INotifyPropertyChanged
{
    readonly StringBuilder _log = new();
    readonly Stopwatch _clock = new();
    DispatcherTimer? _ticker;

    /// <summary>The run's steps, in the order LocalExile.exe reported them.</summary>
    public ObservableCollection<StepRow> Steps { get; } = [];

    bool _visible;
    /// <summary>The panel is shown: a run started, and nobody hid it since.</summary>
    public bool Visible
    {
        get => _visible;
        set { if (_visible == value) return; _visible = value; Notify(nameof(Visible)); }
    }

    bool _working;
    public bool Working
    {
        get => _working;
        set { if (_working == value) return; _working = value; Notify(nameof(Working)); Notify(nameof(Elapsed)); }
    }

    /// <summary>"Running for 0:12" while it runs, nothing after: the last step says how it ended.</summary>
    public string Elapsed => _working ? L.Text("Running for {0}", _clock.Elapsed.ToString(@"m\:ss")) : "";

    /// <summary>LocalExile.exe's own lines, stamped; the Details fold shows them.</summary>
    public string Log => _log.ToString();

    public void Begin()
    {
        Steps.Clear();
        _log.Clear();
        Notify(nameof(Log));
        _clock.Restart();
        Working = true;
        Visible = true;
        // Ticks on the window's thread: Begin is called from a button, and the panel is a WPF control.
        _ticker ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background,
            (_, _) => Notify(nameof(Elapsed)), Dispatcher.CurrentDispatcher);
        _ticker.Start();
    }

    public void End()
    {
        _clock.Stop();
        _ticker?.Stop();
        Working = false;
        Notify(nameof(Elapsed));
    }

    public void Append(string line)
    {
        _log.AppendLine($"{DateTime.Now:HH:mm:ss}  {line.TrimEnd()}");
        if (_log.Length > 100_000) _log.Remove(0, _log.Length - 80_000);
        Notify(nameof(Log));
    }

    /// <summary>The panel's ×: the steps of the last run stay for the next time it is shown by a run.</summary>
    public void Hide() => Visible = false;

    public event PropertyChangedEventHandler? PropertyChanged;

    void Notify(string name) => PropertyChanged?.Invoke(this, new(name));
}
