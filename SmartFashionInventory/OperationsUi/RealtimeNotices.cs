using System.Net.Http;
using Microsoft.AspNetCore.SignalR.Client;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.OperationsUi;

internal sealed class RealtimeNotices : IAsyncDisposable
{
    private readonly HubConnection _hub;
    private readonly CancellationTokenSource _stop = new();
    private readonly Action _refresh;
    private readonly HashSet<int> _seen = [];
    private readonly Queue<int> _recent = [];
    private Task? _loop;

    internal RealtimeNotices(StaffApiClient client, Action refresh, Action<int>? arrived = null)
    {
        _refresh = refresh;
        _hub = new HubConnectionBuilder().WithUrl(client.NotificationAddress, options =>
        {
            options.AccessTokenProvider = client.NotificationTokenAsync;
        }).WithAutomaticReconnect().Build();
        _hub.On<int>("NoticeChanged", id =>
        {
            lock (_seen)
            {
                if (!_seen.Add(id)) return;
                _recent.Enqueue(id);
                if (_recent.Count > 256) _seen.Remove(_recent.Dequeue());
            }
            _refresh();
            arrived?.Invoke(id);
        });
        _hub.Reconnected += _ =>
        {
            _refresh();
            return Task.CompletedTask;
        };
    }

    internal void Start() => _loop ??= ConnectAsync(_stop.Token);

    private async Task ConnectAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(6));
        try
        {
            do
            {
                if (_hub.State == HubConnectionState.Disconnected)
                {
                    try { await _hub.StartAsync(stop).ConfigureAwait(false); }
                    catch (Exception) when (!stop.IsCancellationRequested) { }
                }
                // Refetch the authoritative count after reconnect or a prolonged loss of realtime signals.
                _refresh();
            } while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_loop is not null) await _loop.ConfigureAwait(false);
        await _hub.DisposeAsync();
        _stop.Dispose();
    }
}
