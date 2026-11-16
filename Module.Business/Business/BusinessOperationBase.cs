using Module.Business.Services.BusinessOperations;

namespace Module.Business.Business;

/// <summary>
/// 业务操作基类：业务类继承后通过执行上下文读取执行数据、记录日志，并把返回值直接写入 Context.Datas。
/// 业务类无需声明构造函数——实例由执行器创建后经 AttachContext 注入执行上下文，
/// 其余依赖通过公共可写属性由执行器注入（属性注入）。
/// 实例由执行器在每次调用前创建、调用结束后丢弃，方法内可安全使用实例状态。
/// </summary>
internal abstract class BusinessOperationBase
{
    private BusinessExecutionContext _context = null!;

    /// <summary>获取当前执行上下文（执行数据字典、返回值字典、日志与取消令牌）；由执行器在调用前注入。</summary>
    protected BusinessExecutionContext Context => _context;

    /// <summary>获取或设置执行失败原因；方法返回 false 前应赋值，执行器将其作为失败消息，未赋值时使用兜底消息。</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>由执行器在业务方法调用前注入当前执行上下文。</summary>
    /// <param name="context">当前执行上下文。</param>
    internal void AttachContext(BusinessExecutionContext context)
    {
        _context = context;
    }
}
