namespace HandballAsb.Web.EdgeFunctions;

/// <param name="Reached">La Function a répondu : faux sans session ou en cas d'erreur réseau.</param>
/// <param name="HttpSucceeded">Statut HTTP 2xx.</param>
/// <param name="Body">Corps désérialisé, <c>null</c> s'il est absent ou illisible.</param>
public sealed record EdgeFunctionReply<TResponse>(bool Reached, bool HttpSucceeded, TResponse? Body)
    where TResponse : class, IEdgeFunctionResponse
{
    /// <summary>Le corps, si le statut HTTP est un succès et que <paramref name="isSuccess"/> l'accepte.</summary>
    public TResponse? SuccessBody(Func<TResponse, bool> isSuccess) =>
        HttpSucceeded && Body is not null && isSuccess(Body) ? Body : null;

    public string ErrorOr(string fallback) => Body?.Error ?? fallback;
}
