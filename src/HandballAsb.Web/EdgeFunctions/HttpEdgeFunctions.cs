using System.Net.Http.Json;

namespace HandballAsb.Web.EdgeFunctions;

public sealed class HttpEdgeFunctions : IEdgeFunctions
{
    private readonly HttpClient _httpClient;
    private readonly Func<string?> _accessToken;
    private readonly string _supabaseUrl;
    private readonly string _anonKey;

    public HttpEdgeFunctions(IConfiguration configuration, HttpClient httpClient, Func<string?> accessToken)
    {
        _httpClient = httpClient;
        _accessToken = accessToken;
        _supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:Url (wwwroot/appsettings.json).");
        _anonKey = configuration["Supabase:AnonKey"]
            ?? throw new InvalidOperationException("Configuration manquante : Supabase:AnonKey (wwwroot/appsettings.json).");
    }

    public async Task<EdgeFunctionReply<TResponse>> InvokeAsync<TResponse>(
        string name,
        object? payload,
        EdgeFunctionAuth auth = EdgeFunctionAuth.Session)
        where TResponse : class, IEdgeFunctionResponse
    {
        var bearer = auth == EdgeFunctionAuth.Anon ? _anonKey : _accessToken();
        if (bearer is null)
        {
            return new EdgeFunctionReply<TResponse>(Reached: false, HttpSucceeded: false, Body: null);
        }

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_supabaseUrl}/functions/v1/{name}");
            if (payload is not null)
            {
                request.Content = JsonContent.Create(payload);
            }

            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("Authorization", $"Bearer {bearer}");
            response = await _httpClient.SendAsync(request);
        }
        catch (Exception)
        {
            return new EdgeFunctionReply<TResponse>(Reached: false, HttpSucceeded: false, Body: null);
        }

        using (response)
        {
            try
            {
                var body = await response.Content.ReadFromJsonAsync<TResponse>();
                return new EdgeFunctionReply<TResponse>(true, response.IsSuccessStatusCode, body);
            }
            catch (Exception)
            {
                return new EdgeFunctionReply<TResponse>(true, response.IsSuccessStatusCode, null);
            }
        }
    }
}
