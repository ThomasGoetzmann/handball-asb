using HandballAsb.Web.Device;

namespace HandballAsb.Web.Tests.Device;

/// <summary>Adapter en mémoire d'<see cref="IDeviceStorage"/> pour les tests.</summary>
public sealed class InMemoryDeviceStorage : IDeviceStorage
{
    public Dictionary<string, string> Values { get; } = [];

    public string? Get(string key) => Values.GetValueOrDefault(key);

    public void Set(string key, string value) => Values[key] = value;
}
