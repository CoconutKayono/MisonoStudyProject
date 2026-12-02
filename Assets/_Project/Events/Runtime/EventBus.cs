using System;
using System.Collections.Generic;

namespace Study.Events
{
    /// <summary>A synchronous, single-thread event bus. The composition root supplies diagnostics.</summary>
    public sealed class EventBus : IEventBus
    {
        // Each EventTopic<T> key can only be registered with a List<Subscription<T>> value.
        private readonly Dictionary<object, object> subscriptions = new Dictionary<object, object>();
        private readonly IEventDiagnostics diagnostics;
        private bool reportingFailure;

        public EventBus(IEventDiagnostics diagnostics)
        {
            this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        public IDisposable Subscribe<T>(EventTopic<T> topic, Action<T> handler)
        {
            if (topic == null) throw new ArgumentNullException(nameof(topic));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            List<Subscription<T>> listeners;
            if (subscriptions.TryGetValue(topic, out var existing))
            {
                listeners = (List<Subscription<T>>)existing;
                if (listeners.Exists(entry => entry.Handler == handler))
                    throw new InvalidOperationException("The handler is already subscribed to this topic.");
            }
            else
            {
                listeners = new List<Subscription<T>>();
                subscriptions.Add(topic, listeners);
            }

            var entry = new Subscription<T>(handler, removed =>
            {
                listeners.Remove(removed);
                if (listeners.Count == 0) subscriptions.Remove(topic);
            });
            listeners.Add(entry);
            return entry;
        }

        public void Publish<T>(EventTopic<T> topic, T message)
        {
            if (topic == null) throw new ArgumentNullException(nameof(topic));
            if (!subscriptions.TryGetValue(topic, out var existing)) return;

            // Snapshot registrations, not delegates. Disposal invalidates an entry even in
            // this snapshot; a new registration of the same handler gets a different entry.
            var listeners = (List<Subscription<T>>)existing;
            foreach (var entry in listeners.ToArray())
            {
                var handler = entry.Handler;
                if (handler == null) continue;
                try { handler(message); }
                catch (Exception error) { ReportFailure(topic, handler, error); }
            }
        }

        private void ReportFailure<T>(EventTopic<T> topic, Action<T> handler, Exception error)
        {
            if (reportingFailure) return;
            reportingFailure = true;
            try { diagnostics.ReportSubscriberException(topic, handler, error); }
            catch (Exception)
            {
                // A broken diagnostic sink is terminal for this report. Never retry it or
                // publish a diagnostic event here; the next listener must still run.
            }
            finally { reportingFailure = false; }
        }

        private sealed class Subscription<T> : IDisposable
        {
            private Action<Subscription<T>> unsubscribe;
            public Action<T> Handler { get; private set; }

            public Subscription(Action<T> handler, Action<Subscription<T>> unsubscribe)
            {
                Handler = handler;
                this.unsubscribe = unsubscribe;
            }

            public void Dispose()
            {
                if (unsubscribe == null) return;
                Handler = null;
                unsubscribe(this);
                unsubscribe = null;
            }
        }
    }
}
