namespace HandballAsb.Web.EdgeFunctions;

/// <summary>
/// Seam des appels aux Edge Functions Supabase : <see cref="HttpEdgeFunctions"/> en prod,
/// un double en test.
/// </summary>
public interface IEdgeFunctions
{
    Task<EdgeFunctionReply<TResponse>> InvokeAsync<TResponse>(
        string name,
        HttpContent? content,
        EdgeFunctionAuth auth = EdgeFunctionAuth.Session)
        where TResponse : class, IEdgeFunctionResponse;
}
