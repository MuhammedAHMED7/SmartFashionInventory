using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using SmartFashionInventory.Api.Identity;

namespace SmartFashionInventory.Api.Operations;

internal sealed record NoticeConnection(string Id, int User, string AccessHash, string Scope, Action Abort);

internal sealed class NoticeConnections
{
    private readonly ConcurrentDictionary<string, NoticeConnection> _active = new(StringComparer.Ordinal);
    internal NoticeConnection[] Snapshot() => _active.Values.ToArray();
    internal void Add(NoticeConnection connection) => _active[connection.Id] = connection;
    internal void Remove(string id) => _active.TryRemove(id, out _);
}

internal sealed class NotificationHub(StaffIdentity identity, NoticeConnections connections) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var hash = StaffEndpoints.Hash(Context.GetHttpContext()!);
        var actor = await identity.InventoryActorAsync(hash, Context.ConnectionAborted);
        connections.Add(new NoticeConnection(Context.ConnectionId, actor.User.Id, hash, NoticePolicy.SessionScope(actor), Context.Abort));
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
