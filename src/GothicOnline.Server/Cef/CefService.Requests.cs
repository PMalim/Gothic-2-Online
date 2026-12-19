using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace GothicOnline.Cef;

public sealed partial class CefService
{
    private const int MaximumPendingRequests = 16;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private readonly Dictionary<string, Action<Player, IncomingRequest>> requestHandlers = new(StringComparer.Ordinal);
    private readonly Dictionary<PlayerId, Dictionary<string, PendingRequest>> requests = [];

    /// <summary>Handles browser requests on the game thread. The token is cancelled on timeout, page close, disconnect or game-mode stop.</summary>
    public IDisposable OnRequest<TRequest, TResponse>(string name, Func<Player, TRequest, CancellationToken, Task<TResponse>> handler,
        JsonTypeInfo<TRequest>? requestType = null, JsonTypeInfo<TResponse>? responseType = null)
    {
        server.CheckThread();
        CheckName(name);
        ArgumentNullException.ThrowIfNull(handler);
        void Dispatch(Player player, IncomingRequest request)
        {
            TRequest? payload;
            try
            {
                payload = requestType is null
                    ? request.Payload.Deserialize<TRequest>(jsonOptions)
                    : request.Payload.Deserialize(requestType);
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException)
            {
                Reply(player, request.Id, null, "invalid_payload");
                return;
            }
            if (payload is null)
            {
                Reply(player, request.Id, null, "invalid_payload");
                return;
            }
            StartRequest(player, request.Id, token => handler(player, payload, token), responseType);
        }

        if (!requestHandlers.TryAdd(name, Dispatch))
            throw new ArgumentException($"A CEF request handler for '{name}' is already registered.", nameof(name));
        return new RequestSubscription(this, name);
    }

    private void ReceiveRequest(Player player, string json)
    {
        IncomingRequest? request;
        try { request = JsonSerializer.Deserialize<IncomingRequest>(json, jsonOptions); }
        catch (JsonException) { return; }
        if (request?.Id is not { } id || !CefProtocol.IsEventName(id)) return;
        if (requests.TryGetValue(player.Id, out var active) && active.ContainsKey(id)) return;
        if (request.Name is not { } name || !requestHandlers.TryGetValue(name, out var handler))
        {
            Reply(player, id, null, "unknown_request");
            return;
        }
        if (active?.Count >= MaximumPendingRequests)
        {
            Reply(player, id, null, "busy");
            return;
        }
        handler(player, request);
    }

    private void StartRequest<T>(Player player, string id, Func<CancellationToken, Task<T>> handler, JsonTypeInfo<T>? responseType)
    {
        var pending = new PendingRequest();
        if (!requests.TryGetValue(player.Id, out var active)) requests.Add(player.Id, active = new(StringComparer.Ordinal));
        active.Add(id, pending);
        pending.Timer = server.Timers.After(RequestTimeout, () =>
        {
            if (!RemoveRequest(player.Id, id, pending)) return;
            Cancel(pending);
            Reply(player, id, null, "timeout");
        });
        server.Run(async () =>
        {
            T result;
            try
            {
                result = await handler(pending.Source.Token);
            }
            catch (Exception error)
            {
                if (RemoveRequest(player.Id, id, pending))
                {
                    server.Log($"CEF request handler failed: {error}");
                    Reply(player, id, null, "handler_failed");
                }
                return;
            }
            finally { pending.Complete(); }
            if (RemoveRequest(player.Id, id, pending)) ReplyWithValue(player, id, result, responseType);
        });
    }

    private void ReceiveCancellation(Player player, string json)
    {
        string? id;
        try { id = JsonSerializer.Deserialize<string>(json, jsonOptions); }
        catch (JsonException) { return; }
        if (id is not null && requests.TryGetValue(player.Id, out var active) && active.TryGetValue(id, out var pending)
            && RemoveRequest(player.Id, id, pending)) Cancel(pending);
    }

    private bool RemoveRequest(PlayerId player, string id, PendingRequest pending)
    {
        if (!requests.TryGetValue(player, out var active) || !active.TryGetValue(id, out var current)
            || !ReferenceEquals(current, pending)) return false;
        active.Remove(id);
        if (active.Count == 0) requests.Remove(player);
        pending.Timer?.Cancel();
        return true;
    }

    private void CancelPlayerRequests(PlayerId player)
    {
        if (!requests.Remove(player, out var active)) return;
        foreach (var request in active.Values) Cancel(request);
    }

    internal void CancelRequests()
    {
        foreach (var player in requests.Keys.ToArray()) CancelPlayerRequests(player);
    }

    private void Cancel(PendingRequest request)
    {
        try { request.Cancel(); }
        catch (AggregateException error) { server.Log($"CEF request cancellation failed: {error}"); }
    }

    private void ReplyWithValue<T>(Player player, string id, T result, JsonTypeInfo<T>? responseType)
    {
        JsonElement value;
        try
        {
            value = responseType is null ? JsonSerializer.SerializeToElement(result, jsonOptions)
                : JsonSerializer.SerializeToElement(result, responseType);
        }
        catch (Exception failure) when (failure is ArgumentException or JsonException or NotSupportedException)
        {
            server.Log($"CEF response could not be encoded: {failure.Message}");
            Reply(player, id, null, "invalid_response");
            return;
        }
        Reply(player, id, value, null);
    }

    private void Reply(Player player, string id, JsonElement? value, string? error)
    {
        if (!player.IsValid) return;
        CSharpCefServerMessage message;
        try { message = EncodeMessage(CefProtocol.ResponseSignal, new OutgoingResponse(id, value, error)); }
        catch (Exception failure) when (failure is ArgumentException or JsonException or NotSupportedException)
        {
            server.Log($"CEF response could not be encoded: {failure.Message}");
            message = EncodeMessage(CefProtocol.ResponseSignal, new OutgoingResponse(id, null, "invalid_response"));
        }
        server.Network.Send(player, message);
    }

    private sealed record IncomingRequest(string Id, string Name, JsonElement Payload);
    private sealed record OutgoingResponse(string Id, JsonElement? Value, string? Error);

    private sealed class RequestSubscription(CefService service, string name) : IDisposable
    {
        private CefService? owner = service;
        public void Dispose()
        {
            if (owner is not { } current) return;
            if (!current.server.IsDisposed)
            {
                current.server.CheckThread();
                current.requestHandlers.Remove(name);
            }
            owner = null;
        }
    }
}
