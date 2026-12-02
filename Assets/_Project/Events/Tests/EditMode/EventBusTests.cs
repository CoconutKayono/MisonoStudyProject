using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Study.Events.Tests
{
    public sealed class EventBusTests : IEventDiagnostics
    {
        private IEventBus bus;
        private EventTopic<int> topic;
        private readonly List<int> received = new List<int>();
        private readonly List<Exception> reports = new List<Exception>();
        private Action onReport;
        private object reportedTopic;
        private Delegate reportedHandler;

        [SetUp]
        public void SetUp()
        {
            bus = new EventBus(this);
            topic = new EventTopic<int>();
            received.Clear();
            reports.Clear();
            onReport = null;
            reportedTopic = null;
            reportedHandler = null;
        }

        void IEventDiagnostics.ReportSubscriberException<T>(EventTopic<T> source, Action<T> handler, Exception error)
        {
            reports.Add(error);
            reportedTopic = source;
            reportedHandler = handler;
            onReport?.Invoke();
        }

        [TearDown]
        public void CheckForUnexpectedFailures() => Assert.That(reports, Is.Empty);

        [Test]
        public void PublishCompletesInRegistrationOrderOnTheCallingThread()
        {
            int publishingThread = Environment.CurrentManagedThreadId;
            var threads = new List<int>();
            IEventPublisher publisher = bus;
            IEventSubscriber subscriber = bus;
            publisher.Publish(topic, 0);
            subscriber.Subscribe(topic, value =>
            {
                threads.Add(Environment.CurrentManagedThreadId);
                received.Add(value);
            });
            subscriber.Subscribe(topic, value =>
            {
                threads.Add(Environment.CurrentManagedThreadId);
                received.Add(value + 1);
            });
            publisher.Publish(topic, 5);
            Assert.That(received, Is.EqualTo(new[] { 5, 6 }));
            Assert.That(threads, Is.All.EqualTo(publishingThread));
        }

        [Test]
        public void RoutingRequiresBothTheSameBusAndTheSameTopic()
        {
            var otherTopic = new EventTopic<int>();
            IEventBus otherBus = new EventBus(this);
            bus.Subscribe(topic, received.Add);
            bus.Subscribe(otherTopic, received.Add);
            otherBus.Subscribe(topic, received.Add);
            bus.Publish(topic, 1);
            otherBus.Publish(topic, 2);
            bus.Publish(otherTopic, 3);
            otherBus.Publish(otherTopic, 4);
            Assert.That(received, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void RejectsDuplicateActiveDelegateAndOldHandleCannotDisposeReplacement()
        {
            var original = bus.Subscribe(topic, received.Add);
            Assert.Throws<InvalidOperationException>(() => bus.Subscribe(topic, received.Add));
            bus.Publish(topic, 1);
            original.Dispose();
            bus.Publish(topic, 2);
            var replacement = bus.Subscribe(topic, received.Add);
            original.Dispose();
            bus.Publish(topic, 3);
            replacement.Dispose();
            bus.Publish(topic, 4);
            Assert.That(received, Is.EqualTo(new[] { 1, 3 }));
        }

        [Test]
        public void DisposeAndResubscribeDuringDeliverySkipsOldAndNewEntriesInOuterSnapshot()
        {
            IDisposable second = null;
            bus.Subscribe(topic, value =>
            {
                if (value != 1) return;
                second.Dispose();
                bus.Subscribe(topic, received.Add);
            });
            second = bus.Subscribe(topic, received.Add);
            bus.Publish(topic, 1);
            bus.Publish(topic, 2);
            Assert.That(received, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void SelfDisposalAndRecreationOfEmptyTopicTakeEffectInNestedPublication()
        {
            IDisposable first = null;
            first = bus.Subscribe(topic, value =>
            {
                received.Add(value);
                first.Dispose();
                bus.Subscribe(topic, next => received.Add(next * 10));
                bus.Publish(topic, 2);
            });
            bus.Publish(topic, 1);
            bus.Publish(topic, 3);
            Assert.That(received, Is.EqualTo(new[] { 1, 20, 30 }));
        }

        [Test]
        public void NestedPublishIsDepthFirstWithItsOwnSnapshot()
        {
            bus.Subscribe(topic, value =>
            {
                received.Add(value);
                if (value != 1) return;
                bus.Subscribe(topic, inner => received.Add(inner + 100));
                bus.Publish(topic, 2);
            });
            bus.Subscribe(topic, value => received.Add(value + 10));
            bus.Publish(topic, 1);
            Assert.That(received, Is.EqualTo(new[] { 1, 2, 12, 102, 11 }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HandlerFailureIsReportedWithContextAndDeliveryContinues(bool diagnosticsThrow)
        {
            var failure = new InvalidOperationException("handler");
            Action<int> faulty = _ => throw failure;
            bus.Subscribe(topic, faulty);
            bus.Subscribe(topic, received.Add);
            if (diagnosticsThrow) onReport = () => throw new InvalidOperationException("diagnostics");

            bus.Publish(topic, 1);
            bus.Publish(topic, 2);
            Assert.That(received, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(reports, Is.EqualTo(new[] { failure, failure }));
            Assert.That(reportedTopic, Is.SameAs(topic));
            Assert.That(reportedHandler, Is.SameAs(faulty));
            reports.Clear();
        }

        [Test]
        public void FailureInsideDiagnosticCallbackDoesNotRecursivelyInvokeDiagnostics()
        {
            var failure = new InvalidOperationException("handler");
            bus.Subscribe(topic, _ => throw failure);
            bus.Subscribe(topic, received.Add);
            // Bound the callback itself so a broken recursion guard causes an assertion failure.
            onReport = () =>
            {
                if (reports.Count == 1) bus.Publish(topic, 2);
            };
            bus.Publish(topic, 1);
            Assert.That(received, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(reports, Is.EqualTo(new[] { failure }));
            reports.Clear();
        }

        [Test]
        public void StronglyTypedPayloadIsForwardedWithoutValidationOrConversion()
        {
            var names = new EventTopic<string>();
            var seen = new List<string>();
            bus.Subscribe(names, seen.Add);
            bus.Publish(names, null);
            bus.Publish(names, "ready");
            Assert.That(seen, Is.EqualTo(new string[] { null, "ready" }));
        }
    }
}
