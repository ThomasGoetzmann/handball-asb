namespace HandballAsb.Web.Device;

/// <summary>Stockage clé/valeur propre à l'appareil, synchrone : localStorage en prod, mémoire en test.</summary>
public interface IDeviceStorage
{
    string? Get(string key);

    void Set(string key, string value);
}
