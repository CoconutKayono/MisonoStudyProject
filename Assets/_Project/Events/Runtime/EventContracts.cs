using System;

namespace Study.Events
{
    /// <summary>
    /// 强类型事件通道，通过对象引用标识不同的通道。
    /// 通道可以由单个业务实例或整个游戏会话持有。
    /// </summary>
    public sealed class EventTopic<T> { }

    public interface IEventPublisher
    {
        /// <summary>
        /// 在所属线程上，按照订阅注册顺序同步投递事件，
        /// 所有本轮需要执行的回调完成后才返回。
        ///
        /// 发生嵌套发布时，内层事件投递完成后，
        /// 才继续执行外层事件的剩余回调。
        ///
        /// 每次发布仅投递给发布开始时已经存在，
        /// 且轮到执行时仍处于有效状态的订阅者。
        ///
        /// 订阅者或诊断机制产生的异常不得向外传播，
        /// 也不得中断后续事件投递。
        /// </summary>
        void Publish<T>(EventTopic<T> topic, T message);
    }

    public interface IEventSubscriber
    {
        /// <summary>
        /// 在所属线程上建立事件订阅。
        ///
        /// 如果在同一个事件总线、同一个事件通道中，
        /// 重复注册相同且仍然有效的委托，
        /// 则抛出 InvalidOperationException 异常。
        ///
        /// 当订阅者的生命周期结束时（例如界面被禁用），
        /// 订阅句柄的持有者必须在所属线程上调用 Dispose 解除订阅。
        ///
        /// 解除订阅具有幂等性，允许重复调用 Dispose，
        /// 不会产生额外影响。
        /// </summary>
        IDisposable Subscribe<T>(
            EventTopic<T> topic,
            Action<T> handler);
    }

    public interface IEventBus :
        IEventPublisher,
        IEventSubscriber
    {
    }

    public interface IEventDiagnostics
    {
        /// <summary>
        /// 同步报告事件处理器执行过程中发生的异常。
        /// 采用尽力而为（Best Effort）的报告策略，
        /// 不保证异常一定能够成功报告。
        /// </summary>
        void ReportSubscriberException<T>(
            EventTopic<T> topic,
            Action<T> handler,
            Exception error);
    }
}