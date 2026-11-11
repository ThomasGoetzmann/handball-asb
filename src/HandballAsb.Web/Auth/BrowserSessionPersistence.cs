using System.Text.Json;
using Microsoft.JSInterop;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Persiste la session Supabase en localStorage.
/// Sans elle, une session recommence à zéro à chaque rechargement — mauvais pour une PWA.
/// Le SDK Gotrue appelle ces méthodes en synchrone : on utilise donc
/// <see cref="IJSInProcessRuntime"/> (Blazor WebAssembly seulement, jamais Server),
/// pour appeler <c>localStorage.getItem/setItem/removeItem</c> directement,
/// sans passer par un module ES (toujours asynchrone).
/// Un localStorage bloqué donne une session non persistée, pas une erreur au démarrage.
/// </summary>
public sealed class BrowserSessionPersistence : IGotrueSessionPersistence<Session>
{
    private const string StorageKey = "handball-asb.supabase.session";

    private readonly IJSInProcessRuntime _jsRuntime;

    public BrowserSessionPersistence(IJSInProcessRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public void SaveSession(Session session)
    {
        var json = JsonSerializer.Serialize(session);
        try
        {
            _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, json);
        }
        catch (JSException)
        {
            // La session reste valable jusqu'au prochain rechargement.
        }
    }

    public void DestroySession()
    {
        try
        {
            _jsRuntime.InvokeVoid("localStorage.removeItem", StorageKey);
        }
        catch (JSException)
        {
            // Stockage inaccessible : aucune session n'a pu y être enregistrée.
        }
    }

    public Session? LoadSession()
    {
        string? json;
        try
        {
            json = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        }
        catch (JSException)
        {
            json = null;
        }

        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Session>(json);
        }
        catch (JsonException)
        {
            // Session illisible : l'utilisateur se reconnecte plutôt que de bloquer le démarrage.
            return null;
        }
    }
}
