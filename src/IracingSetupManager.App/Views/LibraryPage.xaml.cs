using System.Collections.ObjectModel;
using IracingSetupManager.Core.Setups;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Database.Entities;
using IracingSetupManager.Infrastructure.Files.Import;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using IracingSetupManager.App.Services;
using IracingSetupManager.Core.Presentation;
using Windows.UI;

namespace IracingSetupManager.App.Views;

public sealed partial class LibraryPage : Page
{
    private const int PageSize = 500;
    private readonly HashSet<Guid> _setupIds = [];
    private readonly ObservableCollection<LibrarySetupRow> _visibleSetups = [];
    private readonly ObservableCollection<string> _providers = [];
    private readonly ObservableCollection<string> _categories = [];
    private readonly ObservableCollection<string> _cars = [];
    private readonly ObservableCollection<string> _tracks = [];
    private readonly ObservableCollection<string> _weeks = [];
    private readonly ObservableCollection<string> _statuses = [];
    private bool _isListeningForImports;
    private readonly SetupTablePager _pager;
    private readonly TableFilter[] _filters;
    private bool _suppressFilterChanges;

    public LibraryPage()
    {
        _pager = new(() => _visibleSetups.Count, CreatePageRequest, ShowPage);
        InitializeComponent();
        _filters =
        [
            new("provider", "Fournisseur", ProviderFilter),
            new("category", "Catégorie", CategoryFilter),
            new("car", "Voiture", CarFilter),
            new("track", "Circuit", TrackFilter),
            new("week", "Week", WeekFilter),
            new("status", "Statut", StatusFilter)
        ];
        SetupList.ItemsSource = _visibleSetups;
        ProviderFilter.ItemsSource = _providers;
        CategoryFilter.ItemsSource = _categories;
        CarFilter.ItemsSource = _cars;
        TrackFilter.ItemsSource = _tracks;
        WeekFilter.ItemsSource = _weeks;
        StatusFilter.ItemsSource = _statuses;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _pager.IsActive = true;
        await UiOperation.RunAsync(LoadPageAsync, "Impossible de charger la bibliothèque");
    }

    private async Task LoadPageAsync()
    {
        StartListeningForImports();
        await App.Services.LibraryIntegrity.MarkMissingFilesIfDueAsync(TimeSpan.FromMinutes(10));
        await ReloadAsync(true);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _pager.Deactivate();
        if (!_isListeningForImports) return;
        App.Services.Monitoring.ImportCompleted -= OnImportCompleted;
        _isListeningForImports = false;
    }

    private void StartListeningForImports()
    {
        if (_isListeningForImports) return;
        App.Services.Monitoring.ImportCompleted += OnImportCompleted;
        _isListeningForImports = true;
    }

    private void OnImportCompleted(object? sender, SetupImportResult result)
    {
        if (result.Outcome != SetupImportOutcome.Imported || string.IsNullOrWhiteSpace(result.Sha256)) return;
        DispatcherQueue.TryEnqueue(async () =>
        {
            await UiOperation.RunAsync(async () =>
            {
                if (!IsLoaded) return;
                var setup = await App.Services.QueryService.GetBySha256Async(result.Sha256);
                if (setup is not null) AddOrUpdateSetup(setup);
            }, "Impossible d’actualiser la bibliothèque après l’import");
        });
    }

    private async Task ReloadAsync(bool refreshOptions = false)
    {
        if (refreshOptions)
        {
            var options = await App.Services.QueryService.GetFilterOptionsAsync();
            _suppressFilterChanges = true;
            try
            {
                FilterPresentation.ResetOptions(_providers, options.Providers);
                FilterPresentation.ResetOptions(_categories, options.Categories);
                FilterPresentation.ResetOptions(_cars, options.Cars);
                FilterPresentation.ResetOptions(_tracks, options.Tracks);
                FilterPresentation.ResetOptions(_weeks, options.Weeks);
                FilterPresentation.ResetOptions(_statuses, options.Statuses);
            }
            finally { _suppressFilterChanges = false; }
        }
        await ResetPagesAsync();
    }

    private void AddOrUpdateSetup(SetupEntity setup)
    {
        FilterPresentation.AddOption(_providers, setup.Provider);
        FilterPresentation.AddOption(_categories, setup.Category);
        FilterPresentation.AddOption(_cars, setup.Car);
        FilterPresentation.AddOption(_tracks, setup.Track);
        FilterPresentation.AddOption(_weeks, setup.WeekDisplay);
        FilterPresentation.AddOption(_statuses, setup.StatusDisplay);

        var isVisible = MatchesCurrentFilters(setup);
        var visibleIndex = IndexOf(_visibleSetups.Select(item => item.Setup), setup.Id);
        if (visibleIndex >= 0 && isVisible) _visibleSetups[visibleIndex] = CreateRow(setup, visibleIndex);
        else if (visibleIndex >= 0)
        {
            _visibleSetups.RemoveAt(visibleIndex);
            _setupIds.Remove(setup.Id);
            _pager.TotalCount = Math.Max(0, _pager.TotalCount - 1);
        }
        else if (isVisible && _setupIds.Add(setup.Id))
        {
            _visibleSetups.Add(CreateRow(setup, _visibleSetups.Count));
            _pager.TotalCount++;
        }
        UpdateEmptyState();
    }

    private async void OnRemoveMissing(object sender, RoutedEventArgs e)
    {
        await UiOperation.RunAsync(RemoveMissingAsync, "Impossible de retirer les fichiers manquants");
    }

    private async Task RemoveMissingAsync()
    {
        var selected = (await App.Services.QueryService.GetIdsByStatusAsync(SetupStatus.FichierManquant)).ToArray();
        if (selected.Length == 0) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Retirer de la bibliothèque ?",
            Content = $"{selected.Length} entrée(s) seront retirées. Aucun fichier ne sera supprimé.",
            PrimaryButtonText = "Retirer",
            CloseButtonText = "Annuler",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ApplyActionStyles().ShowAsync() != ContentDialogResult.Primary) return;
        await App.Services.LibraryIntegrity.RemoveMissingEntriesAsync(selected);
        foreach (var id in selected)
        {
            _setupIds.Remove(id);
            var index = IndexOf(_visibleSetups.Select(item => item.Setup), id);
            if (index >= 0) _visibleSetups.RemoveAt(index);
        }
        _pager.TotalCount = Math.Max(0, _pager.TotalCount - selected.Length);
        UpdateEmptyState();
    }

    private async void OnDeleteRejected(object sender, RoutedEventArgs e) =>
        await UiOperation.RunAsync(DeleteRejectedAsync, "Impossible de supprimer les setups refusés");

    private async Task DeleteRejectedAsync()
    {
        var selected = SetupList.SelectedItems.OfType<LibrarySetupRow>()
            .Where(item => item.Setup.Status == SetupStatus.Refuse)
            .Take(500).ToArray();
        if (selected.Length == 0)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "Aucun setup refusé sélectionné", CloseButtonText = "Fermer" }
                .ApplyActionStyles().ShowAsync();
            return;
        }
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Supprimer définitivement ?",
            Content = $"{selected.Length} setup(s) refusé(s) seront supprimés de l’archive et de la bibliothèque. Les fichiers sources et les dossiers iRacing ne seront pas touchés.",
            PrimaryButtonText = "Supprimer",
            CloseButtonText = "Annuler",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ApplyActionStyles().ShowAsync() != ContentDialogResult.Primary) return;
        var archiveRoot = await App.Services.ArchivePaths.GetAsync();
        if (string.IsNullOrWhiteSpace(archiveRoot)) throw new InvalidOperationException("Le dossier d’archive n’est pas configuré.");
        await App.Services.LibraryIntegrity.DeleteRejectedAsync(selected.Select(item => item.Setup.Id).ToArray(), archiveRoot);
        SetupList.SelectedItems.Clear();
        await ReloadAsync(true);
    }

    private async void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_suppressFilterChanges) await _pager.DebounceSearchAsync(ResetPagesAsync);
    }

    private async void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressFilterChanges)
            await UiOperation.RunAsync(ResetPagesAsync, "Impossible d’appliquer les filtres");
    }

    private async void OnClearFilters(object sender, RoutedEventArgs e) =>
        await ClearFilterAsync();

    private async void OnRemoveFilter(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key }) await ClearFilterAsync(key);
    }

    private async Task ClearFilterAsync(string? key = null)
    {
        _suppressFilterChanges = true;
        try { FilterPresentation.Clear(SearchBox, _filters, key); }
        finally { _suppressFilterChanges = false; }
        await UiOperation.RunAsync(ResetPagesAsync, key is null ? "Impossible d’effacer les filtres" : "Impossible de retirer le filtre");
    }

    private Task ResetPagesAsync() => _pager.ResetAsync(() =>
    {
        _visibleSetups.Clear();
        _setupIds.Clear();
        UpdateEmptyState();
    });

    private void ShowPage(SetupPage page)
    {
        foreach (var setup in page.Items)
        {
            if (!_setupIds.Add(setup.Id)) continue;
            _visibleSetups.Add(CreateRow(setup, _visibleSetups.Count));
        }
        UpdateEmptyState();
    }

    private SetupPageRequest CreatePageRequest(int skip) => new(
        skip,
        PageSize,
        SearchBox.Text,
        ProviderFilter.SelectedItem as string,
        CategoryFilter.SelectedItem as string,
        CarFilter.SelectedItem as string,
        TrackFilter.SelectedItem as string,
        Week: WeekFilter.SelectedItem as string,
        Status: StatusFilter.SelectedItem as string);

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) =>
        _pager.LoadNearEnd(DispatcherQueue, args, "Impossible de charger la suite de la bibliothèque");

    private void OnRowPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border row) row.Background = Brush("#FF283D4C");
    }

    private void OnRowPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border { DataContext: LibrarySetupRow item } row) row.Background = item.RowBackground;
    }

    private static LibrarySetupRow CreateRow(SetupEntity setup, int index)
    {
        var (background, border, foreground, glyph) = setup.Status switch
        {
            SetupStatus.Valide => ("#FF173C26", "#FF28643B", "#FFA9E8B3", "\uE73E"),
            SetupStatus.AVerifier => ("#FF493313", "#FF78541C", "#FFFFD18A", "\uE823"),
            SetupStatus.FichierManquant => ("#FF4B2222", "#FF773331", "#FFFFAAA5", "\uE783"),
            _ => ("#FF183852", "#FF285D84", "#FFA9D8FF", "\uE8B0")
        };
        return new LibrarySetupRow(
            setup,
            Brush(index % 2 == 0 ? "#FF19222C" : "#FF1E2935"),
            Brush(background), Brush(border), Brush(foreground), glyph);
    }

    internal static SolidColorBrush Brush(string value) => new(Color.FromArgb(
        Convert.ToByte(value.Substring(1, 2), 16),
        Convert.ToByte(value.Substring(3, 2), 16),
        Convert.ToByte(value.Substring(5, 2), 16),
        Convert.ToByte(value.Substring(7, 2), 16)));

    private bool MatchesCurrentFilters(SetupEntity item)
    {
        return SetupListFilter.Matches(ToListItem(item), new SetupFilterCriteria(
            SearchBox.Text,
            ProviderFilter.SelectedItem as string,
            CategoryFilter.SelectedItem as string,
            CarFilter.SelectedItem as string,
            TrackFilter.SelectedItem as string,
            WeekFilter.SelectedItem as string,
            StatusFilter.SelectedItem as string));
    }


    private static int IndexOf(IEnumerable<SetupEntity> setups, Guid id)
    {
        var index = 0;
        foreach (var setup in setups)
        {
            if (setup.Id == id) return index;
            index++;
        }
        return -1;
    }

    private void UpdateEmptyState()
    {
        EmptyState.Visibility = _visibleSetups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultCountText.Text = FilterPresentation.CountText(_visibleSetups.Count, _pager.TotalCount);
        FilterPresentation.Rebuild(ActiveFiltersPanel, SearchBox, _filters, OnRemoveFilter);
    }


    private static SetupListItem ToListItem(SetupEntity item) => new(
        item.OriginalFileName, item.Provider, item.Category, item.Car, item.Track,
        item.TrackConfiguration, item.Season, item.SetupType, item.StatusDisplay, item.WeekDisplay);
}

public sealed record LibrarySetupRow(
    SetupEntity Setup,
    SolidColorBrush RowBackground,
    SolidColorBrush StatusBackground,
    SolidColorBrush StatusBorder,
    SolidColorBrush StatusForeground,
    string StatusGlyph)
{
    public SolidColorBrush WeekBackground => BrushFor(Setup.WeekKind, "background");
    public SolidColorBrush WeekBorder => BrushFor(Setup.WeekKind, "border");
    public SolidColorBrush WeekForeground => BrushFor(Setup.WeekKind, "foreground");

    private SolidColorBrush BrushFor(SetupWeekKind kind, string part)
    {
        var colors = SetupWeekPresentation.EffectiveKind(Setup.Week, kind) switch
        {
            SetupWeekKind.Numeric => ("#FF173852", "#FF285D84", "#FFA9D8FF"),
            SetupWeekKind.Nec => ("#FF34294E", "#FF544377", "#FFD5C4FF"),
            SetupWeekKind.NoWeek => ("#FF303238", "#FF4A4E56", "#FFC4C7CC"),
            _ => ("#FF493313", "#FF78541C", "#FFFFD18A")
        };
        return LibraryPage.Brush(part == "background" ? colors.Item1 : part == "border" ? colors.Item2 : colors.Item3);
    }
}
