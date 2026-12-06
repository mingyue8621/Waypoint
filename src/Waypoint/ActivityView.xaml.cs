using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace Waypoint;

/// <summary>Shows one <see cref="ActivityModel"/>: the steps of a run of LocalExile.exe, its timer and, folded, its output.
/// Two of these (the install page's and the Control section's) listen to the same model.</summary>
public partial class ActivityView : UserControl
{
    ActivityModel? _model;

    public ActivityView() => InitializeComponent();

    internal void Attach(ActivityModel model)
    {
        if (_model is { } old)
        {
            old.PropertyChanged -= ModelChanged;
            old.Steps.CollectionChanged -= StepsChanged;
        }
        _model = model;
        StepList.ItemsSource = model.Steps;
        model.PropertyChanged += ModelChanged;
        model.Steps.CollectionChanged += StepsChanged;
        Render();
    }

    void StepsChanged(object? sender, NotifyCollectionChangedEventArgs e) => StepScroll.ScrollToEnd();

    void ModelChanged(object? sender, PropertyChangedEventArgs e) => Render();

    void Render()
    {
        if (_model is null) return;
        Surface.Visibility = _model.Visible ? Visibility.Visible : Visibility.Collapsed;
        Elapsed.Text = _model.Elapsed;
        if (LogBox.Text != _model.Log)
        {
            LogBox.Text = _model.Log;
            LogBox.ScrollToEnd();
        }
    }

    void HideClicked(object sender, RoutedEventArgs e) => _model?.Hide();
}
