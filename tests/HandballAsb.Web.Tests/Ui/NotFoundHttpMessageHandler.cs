using System.Net;

namespace HandballAsb.Web.Tests.Ui;

/// <summary>
/// Répond 404 à toute requête : reproduit l'exécution locale,
/// où ni build-info.json ni features.txt ne sont générés.
/// </summary>
internal sealed class NotFoundHttpMessageHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
}
