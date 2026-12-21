using System.Collections.ObjectModel;
using IracingSetupManager.App.Services;
using IracingSetupManager.Infrastructure.Files.Monitoring;
using IracingSetupManager.Infrastructure.Files.Import;
using IracingSetupManager.Infrastructure.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using IracingSetupManager.Core.Setups;
using IracingSetupManager.Infrastructure.Resilience;

namespace IracingSetupManager.App.Views;

public sealed partial class SynchronizationPage : Page
{
    private const int ResultPageSize = 200;
    private static SynchronizationSelection? sessionSelection;
    private readonly ObservableCollection<SynchronizationResultRow> results = [];
    private readonly Dictionary<string, int> resultIndexes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SynchronizationResultRow> allResultRows = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> resultOrder = [];
    private int visibleResultCapacity = ResultPageSize;
    private bool listening;
    private readonly SingleFlightGate incrementalLoadGate = new();

    public SynchronizationPage()
    {
        InitializeComponent();
        SynchronizationResultsList.ItemsSource = results;
        WeekFilter.ItemsSource = new[] { "Week" }
            .Concat(Enumerable.Range(1, 13).Select(week => $"Week {week:00}"))
            .Concat(["Week NEC", "Week inconnue", "Sans Week"])
            .ToList();
        WeekFilter.SelectedIndex = 0;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(LoadPageAsync, "Impossible de charger la synchronisation", ActionInfo);

    private async Task LoadPageAsync()
    {
        ApplySelection(sessionSelection ?? await App.Services.SynchronizationSelection.GetAsync());
        var automatic = await App.Services.AutomaticMonitoring.IsEnabledAsync();
        var configuredFolders = await App.Services.MonitoredFolders.GetAsync();
        var selection = sessionSelection ?? await App.Services.SynchronizationSelection.GetAsync();
        var hymoActive = await App.Services.HymoMonitoring.IsEnabledAsync()
            && selection.Providers.Contains("HYMO", StringComparer.OrdinalIgnoreCase)
            && selection.Categories.Count > 0;
        SynchronizationModeText.Text = !automatic
            ? "Manuelle uniquement : aucun dossier n’est surveillé en arrière-plan."
            : configuredFolders.Count == 0 && !hymoActive
                ? "Surveillance automatique désactivée : aucune source n’est active."
                : "Automatique : les nouveaux fichiers sont traités en arrière-plan. Vous pouvez aussi lancer une analyse manuelle.";
        ReloadStoredResults();
        if (!listening)
        {
            App.Services.SynchronizationActivity.Changed += OnProgressChanged;
            listening = true;
        }
        SetRunningState(App.Services.Monitoring.IsManualScanRunning);
        if (App.Services.SynchronizationActivity.LastSummary is { } summary) ShowSummary(summary, false);
    }

    private async void OnUnloaded(object sender, RoutedEventArgs e)
    {
        incrementalLoadGate.Exit();
        if (listening)
        {
            App.Services.SynchronizationActivity.Changed -= OnProgressChanged;
            listening = false;
        }
        await UiOperation.RunAsync(SaveSelectionAsync, "Impossible d’enregistrer la sélection");
    }

    private async Task SaveSelectionAsync()
    {
        sessionSelection = ReadSelection();
        await App.Services.SynchronizationSelection.SaveAsync(sessionSelection);
        await App.Services.Monitoring.RefreshFoldersAsync();
    }

    private async void OnScanNow(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(ScanNowAsync, "La synchronisation a échoué", ActionInfo);

    private async Task ScanNowAsync()
    {
        if (App.Services.Monitoring.IsManualScanRunning)
        {
            ShowWarning("Une synchronisation est déjà en cours.");
            return;
        }
        sessionSelection = ReadSelection();
        await App.Services.SynchronizationSelection.SaveAsync(sessionSelection);
        await App.Services.Monitoring.RefreshFoldersAsync();
        if (string.IsNullOrWhiteSpace(await App.Services.ArchivePaths.GetAsync()))
        {
            ShowWarning("Choisissez d’abord le dossier d’archive dans les paramètres.");
            return;
        }
        App.Services.SynchronizationActivity.Clear();
        results.Clear();
        resultIndexes.Clear();
        allResultRows.Clear();
        resultOrder.Clear();
        visibleResultCapacity = ResultPageSize;
        EmptyResultsText.Visibility = Visibility.Visible;
        SetRunningState(true);
        ProgressText.Text = "Recherche des fichiers…";
        ScanProgress.IsIndeterminate = true;
        try
        {
            var summary = await App.Services.Monitoring.ImportNowAsync();
            App.Services.SynchronizationActivity.SetSummary(summary);
            ShowSummary(summary, true);
        }
        finally { SetRunningState(false); }
    }

    private async void OnStopScan(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Interrompre la synchronisation ?",
            Content = "Le fichier en cours sera arrêté proprement. Les fichiers déjà importés seront conservés.",
            PrimaryButtonText = "Interrompre",
            CloseButtonText = "Continuer",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ApplyActionStyles().ShowAsync() == ContentDialogResult.Primary)
        {
            App.Services.Monitoring.CancelImportNow();
            StopScanButton.IsEnabled = false;
            ProgressText.Text = "Arrêt en cours…";
        }
    }

    private void OnClearResults(object sender, RoutedEventArgs e)
    {
        if (App.Services.Monitoring.IsManualScanRunning) return;
        App.Services.SynchronizationActivity.Clear();
        results.Clear();
        resultIndexes.Clear();
        allResultRows.Clear();
        resultOrder.Clear();
        visibleResultCapacity = ResultPageSize;
        EmptyResultsText.Visibility = Visibility.Visible;
        ProgressText.Text = "Progression";
        ProgressCountersText.Text = string.Empty;
        CurrentFileText.Text = string.Empty;
        ScanProgress.Value = 0;
    }

    private void OnSelectDuplicates(object sender, RoutedEventArgs e)
    {
        SynchronizationResultsList.SelectedItems.Clear();
        foreach (var row in results.Where(item => item.StateCode == SynchronizationFileState.Duplicate).Take(500))
            SynchronizationResultsList.SelectedItems.Add(row);
    }

    private async void OnDeleteDuplicates(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(DeleteDuplicatesAsync, "Impossible de supprimer les doublons", ActionInfo);

    private async Task DeleteDuplicatesAsync()
    {
        var selected = SynchronizationResultsList.SelectedItems.OfType<SynchronizationResultRow>()
            .Where(item => item.StateCode == SynchronizationFileState.Duplicate && item.SourceFullyDuplicate)
            .Take(500).ToArray();
        if (selected.Length == 0)
        {
            ShowWarning("Aucun doublon supprimable n’est sélectionné. Une archive mixte n’est jamais supprimée automatiquement.");
            return;
        }
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Supprimer les sources en double ?",
            Content = $"{selected.Length} fichier(s) source seront revérifiés par SHA-256. Les copies conservées dans l’archive ne seront jamais supprimées.",
            PrimaryButtonText = "Supprimer",
            CloseButtonText = "Annuler",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ApplyActionStyles().ShowAsync() != ContentDialogResult.Primary) return;
        var paths = selected.Select(item => item.FullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var outcome = await App.Services.DuplicateCleanup.DeleteVerifiedAsync(paths);
        if (outcome.Deleted > 0)
        {
            App.Services.SynchronizationActivity.Remove(paths.Where(path => !File.Exists(path)));
            foreach (var path in paths.Where(path => !File.Exists(path)).ToArray())
            {
                allResultRows.Remove(path);
                resultOrder.Remove(path);
            }
            RebuildVisibleResults();
        }
        ActionInfo.Severity = outcome.Skipped == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        ActionInfo.Message = $"{outcome.Deleted} doublon(s) source supprimé(s), {outcome.Skipped} ignoré(s) après vérification.";
        ActionInfo.IsOpen = true;
    }

    private void OnOpenSettings(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(SettingsPage));

    private void OnSelectAllProviders(object sender, RoutedEventArgs e) => SetProviderSelection(true);
    private void OnClearProviders(object sender, RoutedEventArgs e) => SetProviderSelection(false);
    private void OnSelectAllCategories(object sender, RoutedEventArgs e) => SetCategorySelection(true);
    private void OnClearCategories(object sender, RoutedEventArgs e) => SetCategorySelection(false);

    private void SetProviderSelection(bool selected)
    {
        foreach (var button in new[] { HymoProvider, GoProvider, GngProvider, VrsProvider, SrsProvider, P1DoksProvider, CdaProvider })
            button.IsChecked = selected;
    }

    private void SetCategorySelection(bool selected)
    {
        foreach (var button in new[] { Gt3Category, Gt4Category, GteCategory, Lmp2Category, Lmp3Category, GtpCategory, PcupCategory, TcrCategory, CaterhamCategory, MonoplaceCategory })
            button.IsChecked = selected;
    }

    private void OnProgressChanged(object? sender, SynchronizationProgress progress)
    {
        if (!listening) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (listening && IsLoaded) ApplyProgress(progress);
        });
    }

    private void ApplyProgress(SynchronizationProgress progress)
    {
        var row = SynchronizationResultRow.From(progress);
        if (!allResultRows.ContainsKey(progress.FilePath)) resultOrder.Add(progress.FilePath);
        allResultRows[progress.FilePath] = row;
        if (MatchesWeek(row))
        {
            if (resultIndexes.TryGetValue(progress.FilePath, out var index)) results[index] = row;
            else if (results.Count < visibleResultCapacity)
            {
                resultIndexes[progress.FilePath] = results.Count;
                results.Add(row);
            }
        }
        else if (resultIndexes.TryGetValue(progress.FilePath, out var visibleIndex)) RemoveVisibleResultAt(visibleIndex);
        EmptyResultsText.Visibility = Visibility.Collapsed;
        if (progress.RowOnly) return;
        ProgressText.Text = progress.Automatic ? "Progression automatique" : "Progression manuelle";
        CurrentFileText.Text = row.FileName;
        if (progress.Total > 0)
        {
            ScanProgress.IsIndeterminate = false;
            ScanProgress.Maximum = progress.Total;
            ScanProgress.Value = progress.Completed;
            UpdateLiveCounters(progress.Completed, progress.Total);
        }
        else
        {
            ScanProgress.IsIndeterminate = progress.State == SynchronizationFileState.Analyzing;
            ProgressCountersText.Text = progress.Automatic ? "Traitement en arrière-plan" : string.Empty;
        }
    }

    private void UpdateLiveCounters(int completed, int total)
    {
        var imported = allResultRows.Values.Sum(item => item.Archive?.Imported ?? (item.StateCode == SynchronizationFileState.Imported ? 1 : 0));
        var duplicates = allResultRows.Values.Sum(item => item.Archive?.Duplicates ?? (item.StateCode == SynchronizationFileState.Duplicate ? 1 : 0));
        var ignored = allResultRows.Values.Sum(item => item.Archive is { } archive
            ? archive.Filtered + archive.Unsupported
            : item.StateCode is SynchronizationFileState.Filtered or SynchronizationFileState.Unsupported ? 1 : 0);
        var errors = allResultRows.Values.Count(item => item.StateCode == SynchronizationFileState.Error);
        ProgressCountersText.Text = $"{completed}/{total} analysés · {imported} importés · {duplicates} doublons · {ignored} ignorés · {errors} erreurs";
    }

    private void ReloadStoredResults()
    {
        results.Clear();
        resultIndexes.Clear();
        allResultRows.Clear();
        resultOrder.Clear();
        visibleResultCapacity = ResultPageSize;
        foreach (var progress in App.Services.SynchronizationActivity.Snapshot())
        {
            var row = SynchronizationResultRow.From(progress);
            allResultRows[progress.FilePath] = row;
            resultOrder.Add(progress.FilePath);
        }
        RebuildVisibleResults();
        EmptyResultsText.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnWeekFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        visibleResultCapacity = ResultPageSize;
        RebuildVisibleResults();
    }

    private bool MatchesWeek(SynchronizationResultRow row) =>
        WeekFilter.SelectedItem is not string selected || selected == "Week" ||
        (row.Archive?.Weeks.Contains(selected, StringComparer.OrdinalIgnoreCase)
            ?? row.WeekDisplay.Equals(selected, StringComparison.OrdinalIgnoreCase));

    private void RebuildVisibleResults()
    {
        results.Clear();
        resultIndexes.Clear();
        foreach (var path in resultOrder)
        {
            if (!allResultRows.TryGetValue(path, out var row) || !MatchesWeek(row)) continue;
            resultIndexes[path] = results.Count;
            results.Add(row);
            if (results.Count >= visibleResultCapacity) break;
        }
        EmptyResultsText.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AppendVisibleResults()
    {
        foreach (var path in resultOrder)
        {
            if (results.Count >= visibleResultCapacity) break;
            if (resultIndexes.ContainsKey(path) || !allResultRows.TryGetValue(path, out var row) || !MatchesWeek(row)) continue;
            resultIndexes[path] = results.Count;
            results.Add(row);
        }
        EmptyResultsText.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RemoveVisibleResultAt(int index)
    {
        var path = results[index].FullPath;
        results.RemoveAt(index);
        resultIndexes.Remove(path);
        for (var current = index; current < results.Count; current++)
            resultIndexes[results[current].FullPath] = current;
        AppendVisibleResults();
    }

    private void OnResultContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (!IsLoaded || args.InRecycleQueue || args.ItemIndex < results.Count - 30 ||
            results.Count >= allResultRows.Count || !incrementalLoadGate.TryEnter()) return;
        if (!DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            try
            {
                if (!IsLoaded) return;
                visibleResultCapacity += ResultPageSize;
                AppendVisibleResults();
            }
            finally { incrementalLoadGate.Exit(); }
        })) incrementalLoadGate.Exit();
    }

    private void ShowSummary(SynchronizationSummary summary, bool showInfo)
    {
        ScanProgress.IsIndeterminate = false;
        ScanProgress.Maximum = Math.Max(1, summary.Detected);
        ScanProgress.Value = summary.Detected;
        ProgressText.Text = summary.Cancelled ? "Synchronisation interrompue" : "Synchronisation terminée";
        CurrentFileText.Text = string.Empty;
        ProgressCountersText.Text = $"{summary.Detected} détecté(s) · {summary.Imported} importé(s) · {summary.Duplicates} doublon(s) · {summary.Filtered} filtré(s) · {summary.Errors} erreur(s) · {summary.Duration.TotalSeconds:N0} s";
        if (!showInfo) return;
        ActionInfo.Severity = summary.Errors > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
        ActionInfo.Message = summary.Cancelled
            ? "Synchronisation interrompue. Les imports terminés ont été conservés."
            : $"Terminé : {summary.Imported} importé(s), {summary.Duplicates} doublon(s), {summary.Filtered} ignoré(s), {summary.Errors} erreur(s).";
        ActionInfo.IsOpen = true;
    }

    private void SetRunningState(bool running)
    {
        ScanNowButton.IsEnabled = !running;
        StopScanButton.IsEnabled = running;
        ClearResultsButton.IsEnabled = !running;
    }

    private void ShowWarning(string message)
    {
        ActionInfo.Severity = InfoBarSeverity.Warning;
        ActionInfo.Message = message;
        ActionInfo.IsOpen = true;
    }

    private SynchronizationSelection ReadSelection() => new(
        SelectedValues((HymoProvider, "HYMO"), (GoProvider, "GO Setups"), (GngProvider, "Grid & Go"),
            (VrsProvider, "VRS"), (SrsProvider, "SRS"), (P1DoksProvider, "P1Doks"),
            (CdaProvider, "Coach Dave Academy (CDA)")),
        SelectedValues((Gt3Category, "GT3"), (Gt4Category, "GT4"), (GteCategory, "GTE"),
            (Lmp2Category, "LMP2"), (Lmp3Category, "LMP3"), (GtpCategory, "GTP"), (PcupCategory, "PCUP"), (TcrCategory, "TCR"), (CaterhamCategory, "CATERHAM"), (MonoplaceCategory, "MONOPLACE")));

    private void ApplySelection(SynchronizationSelection selection)
    {
        SetChecked(selection.Providers, (HymoProvider, "HYMO"), (GoProvider, "GO Setups"),
            (GngProvider, "Grid & Go"), (VrsProvider, "VRS"), (SrsProvider, "SRS"),
            (P1DoksProvider, "P1Doks"), (CdaProvider, "Coach Dave Academy (CDA)"));
        SetChecked(selection.Categories, (Gt3Category, "GT3"), (Gt4Category, "GT4"),
            (GteCategory, "GTE"), (Lmp2Category, "LMP2"), (Lmp3Category, "LMP3"),
            (GtpCategory, "GTP"), (PcupCategory, "PCUP"), (TcrCategory, "TCR"), (CaterhamCategory, "CATERHAM"), (MonoplaceCategory, "MONOPLACE"));
    }

    private static IReadOnlyList<string> SelectedValues(params (CheckBox Box, string Value)[] items) =>
        items.Where(item => item.Box.IsChecked == true).Select(item => item.Value).ToList();

    private static void SetChecked(IReadOnlyList<string> selected, params (CheckBox Box, string Value)[] items)
    {
        var values = selected.ToHashSet(StringComparer.Ordinal);
        foreach (var item in items) item.Box.IsChecked = values.Contains(item.Value);
    }

    private sealed record SynchronizationResultRow(
        string FullPath,
        string FileName,
        string WeekDisplay,
        SetupWeekKind WeekKind,
        SynchronizationFileState StateCode,
        string State,
        string Message,
        bool SourceFullyDuplicate,
        bool NeedsTelemetryCar,
        SynchronizationArchiveReport? Archive)
    {
        public Visibility TelemetryCompletionVisibility => NeedsTelemetryCar ? Visibility.Visible : Visibility.Collapsed;
        public IReadOnlyList<string> FilteredEntries => Archive?.FilteredEntries ?? [];
        public Visibility FilteredEntriesVisibility => FilteredEntries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public SolidColorBrush StateBackground => LibraryPage.Brush(StateCode switch
        {
            SynchronizationFileState.Imported => "#FF173C26",
            SynchronizationFileState.Duplicate => "#FF183852",
            SynchronizationFileState.Error => "#FF4B2222",
            SynchronizationFileState.Filtered or SynchronizationFileState.Unsupported => "#FF493313",
            _ => "#FF292D34"
        });

        public SolidColorBrush StateBorder => LibraryPage.Brush(StateCode switch
        {
            SynchronizationFileState.Imported => "#FF28643B",
            SynchronizationFileState.Duplicate => "#FF285D84",
            SynchronizationFileState.Error => "#FF773331",
            SynchronizationFileState.Filtered or SynchronizationFileState.Unsupported => "#FF78541C",
            _ => "#FF454B55"
        });

        public SolidColorBrush StateForeground => LibraryPage.Brush(StateCode switch
        {
            SynchronizationFileState.Imported => "#FFA9E8B3",
            SynchronizationFileState.Duplicate => "#FFA9D8FF",
            SynchronizationFileState.Error => "#FFFFAAA5",
            SynchronizationFileState.Filtered or SynchronizationFileState.Unsupported => "#FFFFD18A",
            _ => "#FFE2E6EC"
        });

        public static SynchronizationResultRow From(SynchronizationProgress progress) => new(
            progress.FilePath,
            Path.GetFileName(progress.FilePath),
            progress.Archive is { Weeks.Count: > 1 } ? "Weeks multiples" : progress.Result?.WeekDisplay ?? "—",
            progress.Result?.WeekKind ?? SetupWeekKind.Unknown,
            progress.State,
            progress.State switch
            {
                SynchronizationFileState.Detected => "Détecté",
                SynchronizationFileState.Analyzing => "Analyse",
                SynchronizationFileState.Imported => TelemetryCopyService.IsSupported(progress.FilePath) ? "Copié" : "Importé",
                SynchronizationFileState.Duplicate => "Doublon",
                SynchronizationFileState.Filtered => progress.Result?.NeedsTelemetryCar == true
                    ? "À compléter" : "Ignoré",
                SynchronizationFileState.Unsupported => "Ignoré",
                SynchronizationFileState.Error => "Erreur",
                SynchronizationFileState.ArchiveProcessed => "Traité",
                _ => "Interrompu"
            },
            progress.Message,
            progress.Result?.SourceFullyDuplicate == true,
            progress.Result?.NeedsTelemetryCar == true,
            progress.Archive);
    }
}
