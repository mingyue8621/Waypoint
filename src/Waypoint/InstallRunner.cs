using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Threading;

namespace Waypoint;

/// <summary>
/// One run of LocalExile.exe, with its steps and output on <see cref="Activity"/>. The release's install page and the
/// servers-only Control section both start through this, so there is one way a run goes and one panel that shows it; only
/// what comes before a run (a client to fit, a copy of the saves) belongs to the page that asked for it.
/// </summary>
sealed class InstallRunner(Shared shared)
{
    StepRow? _row;
    string? _stage;

    public ActivityModel Activity { get; } = new();

    /// <summary>The words the install page shows as its headline while a run goes; null between runs.</summary>
    public Func<string>? Headline { get; private set; }

    public bool Working { get; private set; }

    /// <summary>Stop was pressed: the run that ends is the Stop's, not a failure.</summary>
    public bool Stopping { get; set; }

    /// <summary>What LocalExile.exe answered, when it could not finish: a sentence for the page.</summary>
    public string? Failure { get; private set; }

    public LocalExileResult? Result { get; private set; }

    public bool WithClient { get; private set; } = true;

    /// <summary>The step a Stop may not cut short (it writes the client or the keys).</summary>
    public string? Stage => _stage;

    /// <summary>Every step and the headline: the install page redraws what it says of the run.</summary>
    public event Action? Changed;

    public async Task<LocalExileResult?> RunAsync(string folder, string[] arguments, bool withClient, Func<string> headline,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        WithClient = withClient;
        Headline = headline;
        Failure = null;
        Result = null;
        _row = null;
        _stage = null;
        Working = true;
        Stopping = false;
        Activity.Begin();
        Changed?.Invoke();
        var ready = new TaskCompletionSource();
        LocalExileResult? result = null;
        try
        {
            // Queued: the events come from the tool's threads.
            var run = LocalExileTool.RunAsync(folder, arguments,
                item => Post(() => Event(item, ready)),
                line => Post(() =>
                {
                    shared.Logs.Write($"LocalExile: {line}");
                    Activity.Append(line);
                }),
                environment: environment);
            await shared.RunExclusiveAsync("LocalExile.exe", () => Task.WhenAny(ready.Task, run));
            result = await run;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Failure = ex.Message;
            shared.Logs.Write($"LocalExile.exe could not run: {ex.Message}", Severity.Error);
        }
        Working = false;
        Headline = null;
        Activity.End();
        Finish(result);
        Result = result;
        Changed?.Invoke();
        return Failure is null ? result : null;
    }

    static void Post(Action action)
    {
        Dispatcher? dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }

    void Event(LocalExileEvent item, TaskCompletionSource ready)
    {
        if (item.Message is { } message)
        {
            shared.Logs.Write($"LocalExile: {message}", item.Name == "error" ? Severity.Error : item.Name == "warning" ? Severity.Warning : null);
            Activity.Append(item.Name is "warning" or "error" ? $"{item.Name}: {message}" : message);
        }
        switch (item.Name)
        {
            case "step" or "progress":
                _stage = item.Id;
                string name = LocalExileReleases.Stage(item.Id, item.Message ?? L.Text("Starting the game"));
                if (_row?.Name != name)
                {
                    _row?.Show(SetupState.Done, "");
                    Activity.Steps.Add(_row = new StepRow(name));
                }
                _row!.Show(SetupState.Running, item.Message ?? "");
                Headline = () => LocalExileReleases.Stage(item.Id, item.Message ?? L.Text("Starting the game"));
                break;
            case "ready":
                _stage = null;
                Headline = null;
                _row?.Show(SetupState.Done, "");
                _row = null;
                var running = new StepRow(WithClient ? L.Text("The game is running") : L.Text("The servers are running"));
                running.Show(SetupState.Done, "");
                Activity.Steps.Add(running);
                ready.TrySetResult();
                break;
        }
        Changed?.Invoke();
    }

    void Finish(LocalExileResult? result)
    {
        if (Stopping || result is { Code: 0 })
        {
            _row?.Show(Stopping ? SetupState.Stopped : SetupState.Done, "");
            return;
        }
        _stage = null;
        if (result?.NeededOption is not null || result?.Code == LocalExileResult.NeedsInput)
        {
            _row?.Show(SetupState.Stopped, "");
            return;
        }
        Failure ??= result?.Error?.Split('\n')[0];
        _row?.Show(SetupState.Failed, Failure ?? "");
    }
}
