using System.Threading;

namespace MouseWithoutBorders.Core;

// The source of an automatic pull must remain paired with the notification
// that triggered it, independently of any concurrent drag or screen capture.
internal sealed class ClipboardTimeline
{
    internal const int TimeoutMs = 30_000;
    internal sealed record Notice(long Revision, string Source = null, long CopiedAt = 0, CancellationToken Lifetime = default);
    private Notice latest = new(0);

    internal long Revision => Volatile.Read(ref latest).Revision;

    internal void Publish(string source = null, long now = 0, CancellationToken lifetime = default)
    {
        Notice previous, next;
        do
        {
            previous = Volatile.Read(ref latest);
            next = new Notice(previous.Revision + 1, source, now, lifetime);
        }
        while (!ReferenceEquals(Interlocked.CompareExchange(ref latest, next, previous), previous));
    }

    internal Notice TakePending(long now)
    {
        var notice = Volatile.Read(ref latest);
        if (notice.Source == null || !ReferenceEquals(
            Interlocked.CompareExchange(ref latest, new Notice(notice.Revision), notice), notice))
        {
            return null;
        }

        return now - notice.CopiedAt < TimeoutMs && !notice.Lifetime.IsCancellationRequested ? notice : null;
    }

    internal bool TryCommit(long expectedRevision)
    {
        var previous = Volatile.Read(ref latest);
        return previous.Revision == expectedRevision &&
            ReferenceEquals(Interlocked.CompareExchange(ref latest, new Notice(expectedRevision + 1), previous), previous);
    }
}
