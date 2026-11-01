using System.Text.Json;
using HandballAsb.Web.EdgeFunctions;

namespace HandballAsb.Web.Tests.EdgeFunctions;

/// <summary>Double de <see cref="IEdgeFunctions"/> : renvoie la réponse programmée et garde les appels reçus.</summary>
public sealed class InMemoryEdgeFunctions : IEdgeFunctions
{
    private object? _reply;

    public string? LastName { get; private set; }

    public object? LastPayload { get; private set; }

    public string LastPayloadJson => JsonSerializer.Serialize(LastPayload);

    public EdgeFunctionAuth LastAuth { get; private set; }

    public void Replies<TResponse>(bool reached, bool httpSucceeded, TResponse? body)
        where TResponse : class, IEdgeFunctionResponse =>
        _reply = new EdgeFunctionReply<TResponse>(reached, httpSucceeded, body);

    public Task<EdgeFunctionReply<TResponse>> InvokeAsync<TResponse>(
        string name,
        object? payload,
        EdgeFunctionAuth auth = EdgeFunctionAuth.Session)
        where TResponse : class, IEdgeFunctionResponse
    {
        LastName = name;
        LastPayload = payload;
        LastAuth = auth;
        return Task.FromResult(_reply as EdgeFunctionReply<TResponse>
            ?? new EdgeFunctionReply<TResponse>(Reached: false, HttpSucceeded: false, Body: null));
    }
}
