using System.Collections.ObjectModel;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Database.Entities;
using IracingSetupManager.Infrastructure.Iracing;
using IracingSetupManager.Core.Setups;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using System.ComponentModel;
using Microsoft.UI.Xaml.Navigation;
using IracingSetupManager.App.Services;
using IracingSetupManager.Infrastructure.Resilience;

namespace IracingSetupManager.App.Views;

public sealed partial class IracingCopyPage : Page
{
    private const int PageSize = 500;
    private const int MaxGroupedActionSize = 500;
    private readonly ObservableCollection<CopyRow> rows = [];
    private readonly HashSet<Guid> loadedIds = [];
    private readonly Dictionary<Guid, CopyRow> selectedRows = [];
    private readonly SemaphoreSlim pageLoadLock = new(1, 1);
    private readonly SingleFlightGate incrementalLoadGate = new();
    private bool isPageActive;
    private List<CopyRow> previewRows = [];
    private bool filtersReady;
    private bool previewMode;
    private bool isTeam;
    private string? teamName;
    private int totalCount;
    private int queryVersion;
    private SetupFilterOptions? filterOptions;
    private CancellationTokenSource? searchDelayCancellation;
    private CancellationTokenSource? pageLoadCancellation;
    private bool restoringSelection;

    public IracingCopyPage()
    {
        InitializeComponent();
        SetupList.ItemsSource = rows;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        isTeam = e.Parameter as string == "team";
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        isPageActive = true;
        await UiOperation.RunAsync(LoadPageAsync, "Impossible de charger les setups validés", ActionInfo);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        isPageActive = false;
        Interlocked.Increment(ref queryVersion);
        incrementalLoadGate.Exit();
        searchDelayCancellation?.Cancel();
        pageLoadCancellation?.Cancel();
    }

    private async Task LoadPageAsync()
    {
        if (isTeam)
        {
            PageTitle.Text = "Copie vers G61 Team";
            teamName = await App.Services.IracingTeam.GetNameAsync();
            PageSubtitle.Text = string.IsNullOrWhiteSpace(teamName)
                ? "Définissez d’abord le nom de la Team dans les paramètres."
                : $"Team Garage61 : {teamName} — dossier Garage 61 - {teamName}.";
            FolderPathBox.Text = IracingCopyService.DetectSetupsFolder() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(teamName))
            {
                Show("Indiquez d’abord le nom de la Team dans les paramètres.", InfoBarSeverity.Warning);
            }
        }
        else
        {
            FolderPathBox.Text = IracingCopyService.DetectSetupsFolder() ?? string.Empty;
        }
        await LoadValidatedAsync();
    }

    private async Task LoadValidatedAsync()
    {
        filterOptions = await App.Services.QueryService.GetFilterOptionsAsync(requiredStatus: SetupStatus.Valide);
        previewMode = false;
        previewRows.Clear();
        UpdatePreviewActions();
        PopulateFilters();
        await ResetPagesAsync();
    }

    private void OnDetectFolder(object sender, RoutedEventArgs e)
    {
        FolderPathBox.Text = IracingCopyService.DetectSetupsFolder() ?? string.Empty;
        Show(FolderPathBox.Text.Length > 0 ? "Dossier iRacing détecté." : "Dossier non détecté : sélectionnez-le manuellement.", FolderPathBox.Text.Length > 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private async void OnPickFolder(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(PickFolderAsync, "Impossible de sélectionner le dossier iRacing", ActionInfo);

    private async Task PickFolderAsync()
    {
        var path = await Services.WinUiFolderPicker.PickAsync();
        if (!string.IsNullOrWhiteSpace(path)) FolderPathBox.Text = path;
    }

    private void OnSelectAll(object sender, RoutedEventArgs e) => SetupList.SelectAll();

    private void OnDeselectAll(object sender, RoutedEventArgs e)
    {
        selectedRows.Clear();
        SetupList.SelectedItems.Clear();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (restoringSelection) return;
        foreach (var row in e.AddedItems.OfType<CopyRow>()) selectedRows[row.Id] = row;
        foreach (var row in e.RemovedItems.OfType<CopyRow>()) selectedRows.Remove(row.Id);
    }

    private void OnApplyConflictChoice(object sender, RoutedEventArgs e)
    {
        var choiceIndex = BulkConflictChoice.SelectedIndex switch
        {
            0 => 1,
            1 => 2,
            _ => 0
        };
        if (choiceIndex == 0)
        {
            Show("Choisissez d’abord l’action à appliquer.", InfoBarSeverity.Warning);
            return;
        }

        var conflicts = SetupList.SelectedItems.OfType<CopyRow>().Where(item => item.HasConflict).ToList();
        if (conflicts.Count == 0)
        {
            Show("Sélectionnez au moins un fichier en conflit.", InfoBarSeverity.Warning);
            return;
        }

        foreach (var conflict in conflicts) conflict.ConflictChoiceIndex = choiceIndex;
        Show($"Action appliquée à {conflicts.Count} conflit(s) sélectionné(s).", InfoBarSeverity.Success);
    }

    private async void OnFilterChanged(object sender, object e)
    {
        if (!filtersReady) return;
        if (sender is TextBox)
        {
            searchDelayCancellation?.Cancel();
            var cancellation = searchDelayCancellation = new CancellationTokenSource();
            try
            {
                await Task.Delay(300, cancellation.Token);
                if (!cancellation.IsCancellationRequested)
                    await UiOperation.RunAsync(ApplyFiltersAsync, "Impossible d’appliquer la recherche", ActionInfo);
            }
            catch (OperationCanceledException) { }
            return;
        }
        await UiOperation.RunAsync(ApplyFiltersAsync, "Impossible d’appliquer les filtres", ActionInfo);
    }

    private async void OnClearFilters(object sender, RoutedEventArgs e)
    {
        filtersReady = false;
        SearchBox.Text = string.Empty;
        ProviderFilter.SelectedIndex = 0;
        CategoryFilter.SelectedIndex = 0;
        SeasonFilter.SelectedIndex = 0;
        WeekFilter.SelectedIndex = 0;
        CarFilter.SelectedIndex = 0;
        TrackFilter.SelectedIndex = 0;
        CopyStatusFilter.SelectedIndex = 2;
        filtersReady = true;
        await UiOperation.RunAsync(ApplyFiltersAsync, "Impossible d’effacer les filtres", ActionInfo);
    }

    private async void OnRemoveFilter(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string key }) return;
        filtersReady = false;
        switch (key)
        {
            case "search": SearchBox.Text = string.Empty; break;
            case "provider": ProviderFilter.SelectedIndex = 0; break;
            case "category": CategoryFilter.SelectedIndex = 0; break;
            case "season": SeasonFilter.SelectedIndex = 0; break;
            case "week": WeekFilter.SelectedIndex = 0; break;
            case "car": CarFilter.SelectedIndex = 0; break;
            case "track": TrackFilter.SelectedIndex = 0; break;
            case "copy-status": CopyStatusFilter.SelectedIndex = 2; break;
        }
        filtersReady = true;
        await UiOperation.RunAsync(ApplyFiltersAsync, "Impossible de retirer le filtre", ActionInfo);
    }

    private async void OnCreatePreview(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(CreatePreviewAsync, "Impossible de créer l’aperçu", ActionInfo);

    private async Task CreatePreviewAsync()
    {
        if (string.IsNullOrWhiteSpace(FolderPathBox.Text))
        {
            Show("Sélectionnez d’abord le dossier officiel des setups iRacing.", InfoBarSeverity.Warning);
            return;
        }

        if (isTeam && string.IsNullOrWhiteSpace(teamName))
        {
            Show("Indiquez d’abord le nom de la Team dans les paramètres.", InfoBarSeverity.Warning);
            return;
        }

        var selected = selectedRows.Values.ToList();
        if (selected.Count == 0)
        {
            Show("Sélectionnez au moins un setup validé.", InfoBarSeverity.Warning);
            return;
        }
        if (selected.Count > MaxGroupedActionSize)
        {
            Show($"Une copie groupée peut traiter au maximum {MaxGroupedActionSize} setups.", InfoBarSeverity.Warning);
            return;
        }

        var ids = selected.Select(item => item.Id).ToArray();
        var plan = await App.Services.IracingCopy.CreatePlanAsync(
            ids,
            FolderPathBox.Text,
            teamName: isTeam ? teamName : null);
        var unknownIds = plan.Where(item => item.WeekKind == SetupWeekKind.Unknown)
            .Select(item => item.SetupId).ToHashSet();
        if (unknownIds.Count > 0)
        {
            var description = unknownIds.Count == 1
                ? plan.First(item => unknownIds.Contains(item.SetupId)).OriginalFileName
                : $"{unknownIds.Count} setups avec une Week inconnue";
            var choice = await AskWeekAsync(description);
            if (choice is null)
            {
                Show("Aperçu annulé : aucun choix de Week n’a été confirmé.", InfoBarSeverity.Warning);
                return;
            }
            var choices = unknownIds.ToDictionary(id => id, _ => choice);
            plan = await App.Services.IracingCopy.CreatePlanAsync(
                ids,
                FolderPathBox.Text,
                teamName: isTeam ? teamName : null,
                weekChoices: choices);
        }
        var sourceRows = selected.ToDictionary(item => item.Id);
        previewRows = plan.Select(item => CopyRow.FromPlan(item, sourceRows[item.SetupId])).ToList();
        previewMode = true;
        UpdatePreviewActions();
        PopulateFilters();
        await ApplyFiltersAsync();
        SetupList.SelectAll();
        Show("Aperçu prêt. Vérifiez les destinations et résolvez les conflits.", InfoBarSeverity.Informational);
    }

    private async void OnExitPreview(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(ExitPreviewAsync, "Impossible de quitter l’aperçu", ActionInfo);

    private async Task ExitPreviewAsync()
    {
        await LoadValidatedAsync();
        Show("Aperçu fermé. Vous pouvez modifier votre sélection.", InfoBarSeverity.Informational);
    }

    private void UpdatePreviewActions()
    {
        PreviewButton.Visibility = previewMode ? Visibility.Collapsed : Visibility.Visible;
        CopyButton.Visibility = previewMode ? Visibility.Visible : Visibility.Collapsed;
        ExitPreviewButton.Visibility = previewMode ? Visibility.Visible : Visibility.Collapsed;
        BulkConflictPanel.Visibility = previewMode && previewRows.Any(item => item.HasConflict)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!previewMode) BulkConflictChoice.SelectedIndex = -1;
    }

    private async void OnCopy(object sender, RoutedEventArgs e)
    {
        if (rows.Count == 0 || rows.Any(item => item.Plan is null))
        {
            Show("Créez d’abord l’aperçu des fichiers.", InfoBarSeverity.Warning);
            return;
        }

        var plan = rows.Select(item => item.ToPlan()).ToList();
        var unresolvedConflicts = plan.Where(item => item.HasConflict && item.ConflictChoice == IracingConflictChoice.None).ToList();
        if (unresolvedConflicts.Count > 0)
        {
            var unresolvedDialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Conflits non résolus",
                Content = $"{unresolvedConflicts.Count} fichier(s) présentent encore un conflit. Vous pouvez revenir à l’aperçu ou les ignorer uniquement pour cette copie.",
                PrimaryButtonText = "Ignorer pour cette copie",
                CloseButtonText = "Revenir à l’aperçu",
                DefaultButton = ContentDialogButton.Close
            };
            if (await unresolvedDialog.ApplyActionStyles().ShowAsync() != ContentDialogResult.Primary) return;
            var unresolvedDestinations = unresolvedConflicts.Select(item => item.DestinationPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            plan = plan.Select(item => unresolvedDestinations.Contains(item.DestinationPath)
                ? item with { ConflictChoice = IracingConflictChoice.Skip }
                : item).ToList();
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = isTeam ? "Confirmer la copie vers G61 Team" : "Confirmer la copie vers G61 Perso",
            Content = $"{plan.Count(item => item.ConflictKind != IracingConflictKind.IdenticalContent && item.ConflictChoice != IracingConflictChoice.Skip)} fichier(s) à copier, " +
                      $"{plan.Count(item => item.ConflictKind == IracingConflictKind.IdenticalContent)} déjà présent(s) à vérifier. Les originaux resteront dans l’archive.",
            PrimaryButtonText = "Copier",
            CloseButtonText = "Annuler",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ApplyActionStyles().ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            var result = await App.Services.IracingCopy.ExecuteAsync(
                plan,
                confirmed: true,
                target: isTeam ? IracingCopyTarget.Team : IracingCopyTarget.Personal);
            await LoadValidatedAsync();
            Show($"Copie terminée : {result.Copied} copié(s), {result.AlreadyPresent} déjà présent(s), {result.Skipped} ignoré(s).", InfoBarSeverity.Success);
        }
        catch (Exception exception)
        {
            try { await LoadValidatedAsync(); }
            catch { Show($"Copie interrompue : {exception.Message} La liste n’a pas pu être actualisée.", InfoBarSeverity.Error); return; }
            Show($"Copie interrompue : {exception.Message}", InfoBarSeverity.Error);
        }
    }

    private void Show(string message, InfoBarSeverity severity)
    {
        ActionInfo.Message = message;
        ActionInfo.Severity = severity;
        ActionInfo.IsOpen = true;
    }

    private void PopulateFilters()
    {
        filtersReady = false;
        FillFilter(ProviderFilter, "Fournisseur", previewMode ? previewRows.Select(item => item.Provider) : filterOptions?.Providers ?? []);
        FillFilter(CategoryFilter, "Catégorie", previewMode ? previewRows.Select(item => item.Category) : filterOptions?.Categories ?? []);
        FillFilter(SeasonFilter, "Saison", previewMode ? previewRows.Select(item => item.Season) : filterOptions?.Seasons ?? []);
        FillFilter(WeekFilter, "Week", previewMode ? previewRows.Select(item => item.WeekDisplay) : filterOptions?.Weeks ?? []);
        FillFilter(CarFilter, "Voiture", previewMode ? previewRows.Select(item => item.Car) : filterOptions?.Cars ?? []);
        FillFilter(TrackFilter, "Circuit", previewMode ? previewRows.Select(item => item.Track) : filterOptions?.Tracks ?? []);
        CopyStatusFilter.ItemsSource = new[] { "À copier", "Déjà copiés", "État de copie" };
        CopyStatusFilter.SelectedIndex = previewMode ? 2 : 0;
        filtersReady = true;
    }

    private static void FillFilter(ComboBox filter, string label, IEnumerable<string> values)
    {
        filter.ItemsSource = new[] { label }.Concat(values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase))
            .ToList();
        filter.SelectedIndex = 0;
    }

    private async Task ApplyFiltersAsync()
    {
        if (!previewMode)
        {
            await ResetPagesAsync();
            return;
        }

        var search = SearchBox.Text.Trim();
        var filtered = previewRows.Where(item =>
            MatchesSelection(item.Provider, ProviderFilter) &&
            MatchesSelection(item.Category, CategoryFilter) &&
            MatchesSelection(item.Season, SeasonFilter) &&
            MatchesSelection(item.WeekDisplay, WeekFilter) &&
            MatchesSelection(item.Car, CarFilter) &&
            MatchesSelection(item.Track, TrackFilter) &&
            MatchesCopyStatus(item) &&
            (search.Length == 0 || new[] { item.OriginalFileName, item.Provider, item.Category, item.Season, item.WeekDisplay, item.Car, item.Track }
                .Any(value => value.Contains(search, StringComparison.CurrentCultureIgnoreCase))))
            .ToList();
        ReplaceRows(filtered);
        totalCount = previewRows.Count;
        UpdateResultPresentation();
        RebuildActiveFilters();
    }

    private async Task ResetPagesAsync()
    {
        var version = Interlocked.Increment(ref queryVersion);
        pageLoadCancellation?.Cancel();
        pageLoadCancellation = new CancellationTokenSource();
        ClearVisibleRows();
        loadedIds.Clear();
        totalCount = 0;
        UpdateResultPresentation();
        RebuildActiveFilters();
        await LoadNextPageAsync(version, pageLoadCancellation.Token);
    }

    private async Task LoadNextPageAsync(int version, CancellationToken cancellationToken)
    {
        if (previewMode || rows.Count >= totalCount && totalCount > 0) return;
        try { await pageLoadLock.WaitAsync(cancellationToken); }
        catch (OperationCanceledException) { return; }
        try
        {
            if (version != queryVersion || previewMode || rows.Count >= totalCount && totalCount > 0) return;
            var page = await App.Services.QueryService.GetPageAsync(CreatePageRequest(rows.Count), cancellationToken);
            if (!isPageActive || version != queryVersion || cancellationToken.IsCancellationRequested) return;
            totalCount = page.TotalCount;
            foreach (var setup in page.Items)
            {
                if (loadedIds.Add(setup.Id)) rows.Add(CopyRow.FromSetup(setup, isTeam));
            }
            RestoreVisibleSelection();
            UpdateResultPresentation();
        }
        catch (OperationCanceledException) { }
        finally { pageLoadLock.Release(); }
    }

    private SetupPageRequest CreatePageRequest(int skip) => new(
        skip,
        PageSize,
        SearchBox.Text,
        Selection(ProviderFilter),
        Selection(CategoryFilter),
        Selection(CarFilter),
        Selection(TrackFilter),
        Season: Selection(SeasonFilter),
        Week: Selection(WeekFilter),
        ValidatedOnly: true,
        CopyState: Selection(CopyStatusFilter),
        TeamCopy: isTeam);

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (!isPageActive || previewMode || args.InRecycleQueue || args.ItemIndex < rows.Count - 20 ||
            rows.Count >= totalCount || !incrementalLoadGate.TryEnter()) return;
        var version = queryVersion;
        var cancellationToken = pageLoadCancellation?.Token ?? CancellationToken.None;
        if (!DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, async () =>
        {
            try
            {
                if (!isPageActive || version != queryVersion || cancellationToken.IsCancellationRequested) return;
                await UiOperation.RunAsync(
                    () => LoadNextPageAsync(version, cancellationToken),
                    "Impossible de charger la suite des setups validés",
                    ActionInfo);
            }
            finally { incrementalLoadGate.Exit(); }
        })) incrementalLoadGate.Exit();
    }

    private void ReplaceRows(IEnumerable<CopyRow> replacement)
    {
        restoringSelection = true;
        try
        {
            rows.Clear();
            foreach (var row in replacement) rows.Add(row);
            RestoreVisibleSelectionCore();
        }
        finally { restoringSelection = false; }
    }

    private void ClearVisibleRows()
    {
        restoringSelection = true;
        try { rows.Clear(); }
        finally { restoringSelection = false; }
    }

    private void RestoreVisibleSelection()
    {
        restoringSelection = true;
        try { RestoreVisibleSelectionCore(); }
        finally { restoringSelection = false; }
    }

    private void RestoreVisibleSelectionCore()
    {
        SetupList.SelectedItems.Clear();
        foreach (var row in rows.Where(row => selectedRows.ContainsKey(row.Id)))
            SetupList.SelectedItems.Add(row);
    }

    private void UpdateResultPresentation()
    {
        SelectionSummary.Text = previewMode
            ? $"Aperçu : {rows.Count}/{totalCount} fichier(s), {rows.Count(item => item.HasConflict)} conflit(s) affiché(s)"
            : $"{rows.Count} chargé{(rows.Count > 1 ? "s" : string.Empty)} sur {totalCount} setup(s) validé(s)";
        ResultCountText.Text = $"{rows.Count} affiché{(rows.Count > 1 ? "s" : string.Empty)} sur {totalCount}";
    }

    private void RebuildActiveFilters()
    {
        var search = SearchBox.Text.Trim();
        var active = new List<(string Key, string Label)>();
        if (!string.IsNullOrWhiteSpace(search)) active.Add(("search", $"Recherche : {search}"));
        AddActive(active, "provider", "Fournisseur", Selection(ProviderFilter));
        AddActive(active, "category", "Catégorie", Selection(CategoryFilter));
        AddActive(active, "season", "Saison", Selection(SeasonFilter));
        AddActive(active, "week", "Week", Selection(WeekFilter));
        AddActive(active, "car", "Voiture", Selection(CarFilter));
        AddActive(active, "track", "Circuit", Selection(TrackFilter));
        AddActive(active, "copy-status", "État", Selection(CopyStatusFilter));
        FilterPresentation.Rebuild(ActiveFiltersPanel, active, OnRemoveFilter);
    }

    private string? Selection(ComboBox filter)
    {
        if (filter.SelectedItem is not string value) return null;
        if (filter == CopyStatusFilter) return value == "État de copie" ? null : value;
        return filter.SelectedIndex > 0 ? value : null;
    }

    private static void AddActive(List<(string Key, string Label)> filters, string key, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) filters.Add((key, $"{label} : {value}"));
    }

    private bool MatchesSelection(string value, ComboBox filter) =>
        Selection(filter) is not string selected || value.Equals(selected, StringComparison.OrdinalIgnoreCase);

    private bool MatchesCopyStatus(CopyRow row) =>
        previewMode || CopyStatusFilter.SelectedItem switch
        {
            "À copier" => !row.IsCopied,
            "Déjà copiés" => row.IsCopied,
            _ => true
        };

    private async Task<SetupWeekChoice?> AskWeekAsync(string fileName)
    {
        SetupWeekChoice? selectedWeek = null;
        var weekButtons = new List<ToggleButton>();
        var weekGrid = new Grid { RowSpacing = 8, ColumnSpacing = 8 };
        for (var column = 0; column < 8; column++)
            weekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        weekGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        weekGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = $"Choisissez la semaine commune pour :\n{fileName}", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = "Cette Week sera appliquée à tous les setups de cette copie :", Opacity = 0.75 });
        content.Children.Add(weekGrid);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Choisir la semaine",
            Content = content,
            PrimaryButtonText = "Confirmer",
            CloseButtonText = "Annuler",
            IsPrimaryButtonEnabled = false,
            DefaultButton = ContentDialogButton.Primary
        };

        for (var week = 1; week <= 13; week++)
        {
            var value = week;
            var button = new ToggleButton { Content = week.ToString(), Width = 48, Height = 40 };
            button.Click += (_, _) =>
            {
                foreach (var candidate in weekButtons) candidate.IsChecked = false;
                button.IsChecked = true;
                selectedWeek = SetupWeekChoice.Numeric(value);
                dialog.IsPrimaryButtonEnabled = true;
            };
            Grid.SetRow(button, (week - 1) / 7);
            Grid.SetColumn(button, (week - 1) % 7);
            weekButtons.Add(button);
            weekGrid.Children.Add(button);
        }

        AddSpecialChoice("NEC", SetupWeekChoice.Nec, 0, 7);
        AddSpecialChoice("Sans Week", SetupWeekChoice.NoWeek, 1, 7);

        return await dialog.ApplyActionStyles().ShowAsync() == ContentDialogResult.Primary ? selectedWeek : null;

        void AddSpecialChoice(string label, SetupWeekChoice choice, int row, int column)
        {
            var button = new ToggleButton { Content = label, MinWidth = 78, Height = 40 };
            button.Click += (_, _) =>
            {
                foreach (var candidate in weekButtons) candidate.IsChecked = false;
                button.IsChecked = true;
                selectedWeek = choice;
                dialog.IsPrimaryButtonEnabled = true;
            };
            Grid.SetRow(button, row);
            Grid.SetColumn(button, column);
            weekButtons.Add(button);
            weekGrid.Children.Add(button);
        }
    }

    private sealed class CopyRow : INotifyPropertyChanged
    {
        private int conflictChoiceIndex;
        public event PropertyChangedEventHandler? PropertyChanged;
        public Guid Id { get; init; }
        public required string OriginalFileName { get; init; }
        public required string Car { get; init; }
        public required string Provider { get; init; }
        public required string Category { get; init; }
        public required string Season { get; init; }
        public required string WeekDisplay { get; init; }
        public SetupWeekKind WeekKind { get; init; }
        public required string Track { get; init; }
        public DateTimeOffset? LastCopiedAtUtc { get; init; }
        public int CopyCount { get; init; }
        public IracingCopyPlanItem? Plan { get; init; }
        public bool IsCopied => LastCopiedAtUtc is not null || CopyCount > 0;
        public bool HasConflict => Plan?.HasConflict == true;
        public Visibility ConflictVisibility => HasConflict ? Visibility.Visible : Visibility.Collapsed;
        public string CopyDescription => Plan is not null
            ? HasConflict || Plan.ConflictKind == IracingConflictKind.IdenticalContent
                ? $"{ConflictReason}\nDestination : {Plan.DestinationPath}"
                : Plan.DestinationPath
            : IsCopied
                ? $"Déjà copié ({CopyCount} fois)"
                : "Sélectionnable pour l’aperçu";
        public string ConflictReason => Plan?.ConflictKind switch
        {
            IracingConflictKind.IdenticalContent => "Déjà présent — fichier strictement identique",
            IracingConflictKind.DifferentContent => "Même nom, contenu différent",
            IracingConflictKind.SharedDestination => "Deux fichiers du lot visent la même destination",
            IracingConflictKind.DestinationUnreadable => "Même nom, fichier existant impossible à comparer",
            _ => "Aucun conflit"
        };
        public int ConflictChoiceIndex
        {
            get => conflictChoiceIndex;
            set
            {
                if (conflictChoiceIndex == value) return;
                conflictChoiceIndex = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConflictChoiceIndex)));
            }
        }

        public static CopyRow FromSetup(SetupEntity setup, bool team) => new()
        {
            Id = setup.Id, OriginalFileName = setup.OriginalFileName, Car = setup.Car, Provider = setup.Provider,
            Category = setup.Category, Season = setup.Season ?? string.Empty, WeekDisplay = setup.WeekDisplay, WeekKind = setup.WeekKind, Track = setup.Track,
            LastCopiedAtUtc = team ? setup.LastCopiedToIracingTeamAtUtc : setup.LastCopiedToIracingAtUtc,
            CopyCount = team ? setup.IracingTeamCopyCount : setup.IracingCopyCount
        };
        public static CopyRow FromPlan(IracingCopyPlanItem plan, CopyRow source) => new()
        {
            Id = plan.SetupId, OriginalFileName = plan.OriginalFileName, Car = plan.Car, Provider = source.Provider,
            Category = source.Category, Season = source.Season, WeekDisplay = SetupWeekPresentation.Display(plan.Week, plan.WeekKind), WeekKind = plan.WeekKind, Track = source.Track,
            LastCopiedAtUtc = source.LastCopiedAtUtc, CopyCount = source.CopyCount,
            Plan = plan, ConflictChoiceIndex = 0
        };
        public IracingCopyPlanItem ToPlan() => Plan! with { ConflictChoice = ConflictChoiceIndex switch { 1 => IracingConflictChoice.Skip, 2 => IracingConflictChoice.KeepBoth, _ => IracingConflictChoice.None } };
    }
}
