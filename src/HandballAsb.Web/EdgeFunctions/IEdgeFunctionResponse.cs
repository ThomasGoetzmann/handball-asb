namespace HandballAsb.Web.EdgeFunctions;

/// <summary>Réponse d'une Edge Function : toutes portent un message d'erreur facultatif.</summary>
public interface IEdgeFunctionResponse
{
    string? Error { get; }
}
