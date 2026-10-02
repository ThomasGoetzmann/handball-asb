namespace HandballAsb.Web.Caching;

/// <summary>
/// Cache en mémoire des données de référence peu changeantes (Équipes, Compétitions, Rôles,
/// Utilisateurs, options d'Équipe), partagé par tous les services de la session.
/// </summary>
public sealed class ReferenceDataCache
{
    private readonly TimeProvider _time;
    private readonly Dictionary<string, (DateTimeOffset ExpiresAt, object Task)> _entries = new();

    public ReferenceDataCache(TimeProvider time)
    {
        _time = time;
    }

    public Task<T> GetOrAddAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        var now = _time.GetUtcNow();
        if (_entries.TryGetValue(key, out var entry) && entry.ExpiresAt > now)
        {
            return (Task<T>)entry.Task;
        }

        var task = factory();
        _entries[key] = (now + ttl, task);

        // Un échec ne doit pas rester en cache, sinon chaque appel suivant le rejouerait jusqu'au TTL.
        task.ContinueWith(
            _ => Evict(key, task),
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
        return task;
    }

    public void Clear() => _entries.Clear();

    private void Evict(string key, object task)
    {
        if (_entries.TryGetValue(key, out var entry) && ReferenceEquals(entry.Task, task))
        {
            _entries.Remove(key);
        }
    }
}
