using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;

namespace YFTPd.App.Pages;

public sealed partial class LogsPage : Page
{
    private readonly ObservableCollection<LogEntry> _rows = new();
    private readonly ConcurrentQueue<LogEntry> _pending = new();
    private int _flushScheduled;
    private string _filter = "All";
    private bool _descending = true;
    private bool _loaded;

    public LogsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LogList.ItemsSource = _rows;
        _pending.Clear();
        Interlocked.Exchange(ref _flushScheduled, 0);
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
        _pending.Clear();
        Interlocked.Exchange(ref _flushScheduled, 0);
        base.OnNavigatedFrom(e);
    }

    private void OnLogEntryAdded(LogEntry entry)
    {
        if (!_loaded)
        {
            return;
        }

        _pending.Enqueue(entry);

        if (Interlocked.Exchange(ref _flushScheduled, 1) == 0)
        {
            DispatcherQueue.TryEnqueue(FlushPending);
        }
    }

    private void FlushPending()
    {
        if (!_loaded)
        {
            _pending.Clear();
            Interlocked.Exchange(ref _flushScheduled, 0);
            return;
        }

        // Insertar y refrescar la lista en lotes evita que miles de entradas
        // por segundo bloqueen el hilo de interfaz.
        var processed = 0;
        while (processed < 200 && _pending.TryDequeue(out var entry))
        {
            processed++;
            if (!Matches(entry))
            {
                continue;
            }

            if (_descending)
            {
                _rows.Insert(0, entry);
                while (_rows.Count > 2000)
                {
                    _rows.RemoveAt(_rows.Count - 1);
                }
            }
            else
            {
                _rows.Add(entry);
                while (_rows.Count > 2000)
                {
                    _rows.RemoveAt(0);
                }
            }
        }

        UpdateCounts();
        if (FollowCheck.IsChecked == true)
        {
            ScrollToNewest();
        }

        Interlocked.Exchange(ref _flushScheduled, 0);
        if (!_pending.IsEmpty && Interlocked.Exchange(ref _flushScheduled, 1) == 0)
        {
            DispatcherQueue.TryEnqueue(FlushPending);
        }
    }

    private void Reload()
    {
        _pending.Clear();
        _rows.Clear();
        var entries = App.Instance.Logs.Snapshot().Where(Matches);
        entries = _descending
            ? entries.OrderByDescending(entry => entry.Timestamp)
            : entries.OrderBy(entry => entry.Timestamp);
        foreach (var entry in entries)
        {
            _rows.Add(entry);
        }

        UpdateCounts();
        if (FollowCheck.IsChecked == true)
        {
            ScrollToNewest();
        }
    }

    private void OnSortClick(object sender, RoutedEventArgs e)
    {
        _descending = !_descending;
        SortText.Text = App.Instance.Localization.Translate(
            _descending ? "Más recientes primero" : "Más antiguos primero");
        Reload();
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
            ScrollToNewest();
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

    private void ScrollToNewest()
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var target = _descending ? _rows[0] : _rows[^1];
        DispatcherQueue.TryEnqueue(() => LogList.ScrollIntoView(target));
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
