using HandballAsb.Web.Device;

namespace HandballAsb.Web.Notices;

/// <summary>
/// Mémorise, par appareil (localStorage via <see cref="IDeviceStorage"/>), les messages déjà lus
/// pour ne les afficher qu'une fois. Les identifiants sont séparés par « ; ».
/// </summary>
public sealed class NoticeStore
{
    private const string SeenKey = "handball-asb.notices.seen";

    private readonly IDeviceStorage _storage;

    public NoticeStore(IDeviceStorage storage)
    {
        _storage = storage;
    }

    /// <summary>Premier message de <paramref name="notices"/> pas encore lu, ou <c>null</c>.</summary>
    public Notice? NextUnseen(IEnumerable<Notice> notices)
    {
        var seen = LoadSeen();
        return notices.FirstOrDefault(n => !seen.Contains(n.Id));
    }

    public void MarkSeen(Notice notice)
    {
        var seen = LoadSeen();
        if (seen.Add(notice.Id))
        {
            _storage.Set(SeenKey, string.Join(';', seen));
        }
    }

    private HashSet<string> LoadSeen() =>
        (_storage.Get(SeenKey) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
}
