using System;
using System.Windows.Forms;

namespace MouseWithoutBorders.Core;

// One pending callback per form, with latest-value semantics. A recreated form
// gets a new ticket so a callback posted to the old handle cannot overwrite it.
internal sealed class LatestUiUpdate<T>(Action<T> apply)
{
    private readonly object gate = new();
    private object pending;
    private long ticket;
    private int applying;
    private T latest;

    internal bool IsIdle
    {
        get
        {
            lock (gate)
            {
                return pending == null && applying == 0;
            }
        }
    }

    internal void Post(Control owner, T value)
    {
        if (owner != null && owner.IsHandleCreated && !owner.IsDisposed)
        {
            Post(owner, value, static (form, action) => ((Control)form).BeginInvoke(action));
        }
    }

    internal void Post(object owner, T value, Action<object, Action> post)
    {
        long id;
        lock (gate)
        {
            latest = value;
            if (ReferenceEquals(pending, owner))
            {
                return;
            }

            pending = owner;
            id = ++ticket;
        }

        try
        {
            post(owner, () => Apply(id));
        }
        catch (InvalidOperationException)
        {
            // The form can be disposed during a desktop switch.
            lock (gate)
            {
                if (ticket == id)
                {
                    pending = null;
                }
            }
        }
    }

    private void Apply(long id)
    {
        T current;
        lock (gate)
        {
            if (id != ticket)
            {
                return;
            }

            current = latest;
            pending = null;
            applying++;
        }

        try
        {
            apply(current);
        }
        catch (ObjectDisposedException)
        {
            // The form is shutting down.
        }
        finally
        {
            lock (gate)
            {
                applying--;
            }
        }
    }
}
