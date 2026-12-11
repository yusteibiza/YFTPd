using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;

namespace YFTPd.App.Pages;

public sealed partial class LogsPage : Page
{
    private readonly ObservableCollection<LogEntry> _rows = new();
    private string _filter = "All";
    private bool _loaded;

    public LogsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LogList.ItemsSource = _rows;
        App.Instance.Logs.EntryAdded += OnLogEntryAdded;
        _loaded = true;

        if (FilterCombo.SelectedIndex < 0)
        {
            FilterCombo.SelectedIndex = 0;
        }

        Reload();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        App.Instance.Logs.EntryAdded -= OnLogEntryAdded;
        _loaded = false;
        base.OnNavigatedFrom(e);
    }

    private void OnLogEntryAdded(LogEntry entry)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_loaded || !Matches(entry))
            {
                return;
            }

            _rows.Add(entry);
            while (_rows.Count > 2000)
            {
                _rows.RemoveAt(0);
            }

            UpdateCounts();
            if (FollowCheck.IsChecked == true)
            {
                ScrollToEnd();
            }
        });
    }

    private void Reload()
    {
        _rows.Clear();
        foreach (var entry in App.Instance.Logs.Snapshot())
        {
            if (Matches(entry))
            {
                _rows.Add(entry);
            }
        }

        UpdateCounts();
        if (FollowCheck.IsChecked == true)
        {
            ScrollToEnd();
        }
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loaded)
        {
            return;
        }

        if (FilterCombo.SelectedItem is ComboBoxItem { Tag: string tag })
        {
            _filter = tag;
            Reload();
        }
    }

    private void OnFollowChanged(object sender, RoutedEventArgs e)
    {
        if (FollowCheck.IsChecked == true)
        {
            ScrollToEnd();
        }
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        App.Instance.Logs.Clear();
        _rows.Clear();
        UpdateCounts();
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var path = await PickerHelper.PickSaveTextFileAsync(
            App.Instance.MainWindow,
            $"yftpd-registro-{DateTime.Now:yyyyMMdd-HHmm}.txt");

        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var lines = _rows.Select(entry =>
                $"{entry.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss} {entry.LevelText,-5} [{entry.Source}] {entry.Message}");
            await File.WriteAllLinesAsync(path, lines);
            await DialogHelper.ShowAsync("Registro guardado", $"Se guardaron {_rows.Count} entradas en:\n{path}");
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowErrorAsync("No se pudo guardar el registro", ex.Message);
        }
    }

    private void UpdateCounts()
    {
        CountText.Text = _rows.Count == 1
            ? App.Instance.Localization.Translate("1 entrada")
            : $"{_rows.Count} {App.Instance.Localization.Translate("entradas")}";
        EmptyState.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ScrollToEnd()
    {
        if (_rows.Count == 0)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() => LogList.ScrollIntoView(_rows[^1]));
    }

    private bool Matches(LogEntry entry)
    {
        return _filter switch
        {
            "FTP" => entry.Source == "FTP",
            "SFTP" => entry.Source == "SFTP",
            "App" => entry.Source is not ("FTP" or "SFTP"),
            _ => true,
        };
    }
}
