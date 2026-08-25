using Microsoft.JSInterop;
using Newtonsoft.Json;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Persistance de la session Supabase en localStorage — sans elle, une session recommence à
/// zéro à chaque rechargement de page (mauvaise expérience pour une PWA). Le SDK Gotrue
/// appelle ces méthodes de façon synchrone ; on utilise donc <see cref="IJSInProcessRuntime"/>
/// (disponible seulement en Blazor WebAssembly, jamais en Server) pour appeler directement les
/// fonctions globales <c>localStorage.getItem/setItem/removeItem</c>, sans passer par un module
/// ES (l'import dynamique est toujours asynchrone).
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
        var json = JsonConvert.SerializeObject(session);
        _jsRuntime.InvokeVoid("localStorage.setItem", StorageKey, json);
    }

    public void DestroySession()
    {
        _jsRuntime.InvokeVoid("localStorage.removeItem", StorageKey);
    }

    public Session? LoadSession()
    {
        var json = _jsRuntime.Invoke<string?>("localStorage.getItem", StorageKey);
        return json is null ? null : JsonConvert.DeserializeObject<Session>(json);
    }
}
