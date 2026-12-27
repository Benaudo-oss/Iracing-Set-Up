using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Resilience;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

namespace IracingSetupManager.App.Services;

/// <summary>Coordinates page loading on the UI thread and discards results from obsolete queries.</summary>
internal sealed class SetupTablePager(
    Func<int> visibleCount, Func<int, SetupPageRequest> createRequest, Action<SetupPage> showPage,
    Func<bool>? loadingBlocked = null)
{
    private readonly SemaphoreSlim pageLoadLock = new(1, 1);
    private readonly SingleFlightGate incrementalLoadGate = new();
    private CancellationTokenSource? pageCancellation;
    private CancellationTokenSource? searchCancellation;
    private int queryVersion;

    public bool IsActive { get; set; }
    public int TotalCount { get; set; }
    private CancellationToken PageToken => pageCancellation?.Token ?? CancellationToken.None;
    private bool LoadingBlocked => loadingBlocked?.Invoke() == true || TotalCount > 0 && visibleCount() >= TotalCount;

    public void Deactivate()
    {
        IsActive = false;
        queryVersion++;
        incrementalLoadGate.Exit();
        searchCancellation?.Cancel();
        pageCancellation?.Cancel();
    }

    public Task ResetAsync(Action resetPresentation)
    {
        var version = ++queryVersion;
        pageCancellation?.Cancel();
        pageCancellation = new CancellationTokenSource();
        TotalCount = 0;
        resetPresentation();
        return LoadNextAsync(version, PageToken);
    }

    public Task LoadNextAsync() => LoadNextAsync(queryVersion, PageToken);

    private bool IsCurrent(int version, CancellationToken token) =>
        IsActive && version == queryVersion && !token.IsCancellationRequested;

    private async Task LoadNextAsync(int version, CancellationToken token)
    {
        if (LoadingBlocked) return;
        try { await pageLoadLock.WaitAsync(token); }
        catch (OperationCanceledException) { return; }
        try
        {
            if (version != queryVersion || LoadingBlocked) return;
            var page = await App.Services.QueryService.GetPageAsync(createRequest(visibleCount()), token);
            if (!IsCurrent(version, token)) return;
            TotalCount = page.TotalCount;
            showPage(page);
        }
        catch (OperationCanceledException) { }
        finally { pageLoadLock.Release(); }
    }

    public void LoadNearEnd(DispatcherQueue dispatcher, ContainerContentChangingEventArgs args,
        string errorMessage, InfoBar? infoBar = null)
    {
        var count = visibleCount();
        if (!IsActive || LoadingBlocked || args.InRecycleQueue || args.ItemIndex < count - 20 ||
            count >= TotalCount || !incrementalLoadGate.TryEnter()) return;

        var version = queryVersion;
        var token = PageToken;
        if (!dispatcher.TryEnqueue(DispatcherQueuePriority.Low, async () =>
        {
            try
            {
                if (IsCurrent(version, token))
                    await UiOperation.RunAsync(() => LoadNextAsync(version, token), errorMessage, infoBar);
            }
            finally { incrementalLoadGate.Exit(); }
        })) incrementalLoadGate.Exit();
    }

    public async Task DebounceSearchAsync(Func<Task> reload, InfoBar? infoBar = null)
    {
        searchCancellation?.Cancel();
        using var cancellation = searchCancellation = new CancellationTokenSource();
        try
        {
            await Task.Delay(300, cancellation.Token);
            if (!cancellation.IsCancellationRequested)
                await UiOperation.RunAsync(reload, "Impossible d’appliquer la recherche", infoBar);
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (searchCancellation == cancellation) searchCancellation = null;
        }
    }
}
