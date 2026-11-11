using Microsoft.JSInterop;

namespace HandballAsb.Web.Interop;

/// <summary>
/// Échec d'un appel JS sans repli possible (module introuvable, API navigateur en erreur) :
/// nomme l'appel en cause, là où un <see cref="JSException"/> seul ne le dit pas.
/// </summary>
public sealed class BrowserInteropException : Exception
{
    public BrowserInteropException(string call, JSException innerException)
        : base($"Appel JS « {call} » en échec : {innerException.Message}", innerException)
    {
        Call = call;
    }

    public string Call { get; }
}
