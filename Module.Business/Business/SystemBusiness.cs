using Module.Business.Services.BusinessOperations;
using Shared.Abstractions.Attributes;
using Shared.Infrastructure.Events;
using System;

namespace Module.Business.Business
{
    /// <summary>
    /// 系统内置业务：提供当前用户、视图推送等基础操作。
    /// 设备标识保持为“System”，与既有方案配置中的引用一致。
    /// </summary>
    [DeviceBusiness("System", "系统")]
    internal class SystemBusiness : BusinessOperationBase
    {
        /// <summary>获取或设置事件聚合器；由执行器通过属性注入，脱离执行链调用时允许为空。</summary>
        public IEventAggregator? EventAggregator { get; set; }

        /// <summary>获取当前用户名，写入返回值键“userName”。</summary>
        [BusinessOperation("GetCurrentUserName", "获取当前用户名")]
        [BusinessReturn("UserName", "当前用户名")]
        public bool GetCurrentUserName()
        {
            Context.SetValue("UserName", Environment.UserName);
            return true;
        }

        /// <summary>发送数据到视图层。</summary>
        /// <param name="name">显示到界面的数据名称</param>
        /// <param name="value">数据值</param>
        [BusinessOperation("SendDataToView", "发送数据到视图层")]
        public bool SendDataToView(
            [BusinessParam("显示名称")] string name,
            [BusinessParam("数据值")] string value)
        {
            EventAggregator?.GetEvent<MessageShowView>().Publish(new MessageShowView
            {
                Name = name,
                Value = value
            });
            return true;
        }

        /// <summary>承载发送到视图层的名称和值。</summary>
        public sealed class MessageShowView : PubSubEvent<MessageShowView>
        {
            public string Name { get; set; } = string.Empty;
            public string Value { get; set; } = string.Empty;
        }
    }
}
