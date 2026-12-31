using System;
using System.Collections.Generic;

namespace AdaskoTheBeAsT.Interop.COM.Test;

internal sealed class FakeComActivationExecutor : IComActivationExecutor
{
    public List<string> Calls { get; } = [];

    public Result Execute(string comAssemblyPath, string manifestPath, Action action)
    {
        Calls.Add("Execute1");
        return new Result { Success = true };
    }

    public Result Execute(ICollection<ComPathDescriptor> comPathDescriptors, Action action)
    {
        Calls.Add("ExecuteMany");
        return new Result { Success = true };
    }

    public ComObjectCreationResult<T> Create<T>(string comAssemblyPath, string manifestPath, Func<T> factory)
        where T : class
    {
        Calls.Add("Create1");
        return new ComObjectCreationResult<T> { Success = true };
    }

    public ComObjectCreationResult<T> Create<T>(ICollection<ComPathDescriptor> comPathDescriptors, Func<T> factory)
        where T : class
    {
        Calls.Add("CreateMany");
        return new ComObjectCreationResult<T> { Success = true };
    }

    public Result Free<T>(ComObjectHandle<T> comObjectHandle)
        where T : class
    {
        Calls.Add(nameof(Free));
        return new Result { Success = true };
    }

    public Result Execute(string comAssemblyPath, string manifestPath, Action action, ComActivationOptions? options)
    {
        Calls.Add("Execute1Options");
        return new Result { Success = true };
    }

    public Result Execute(ICollection<ComPathDescriptor> comPathDescriptors, Action action, ComActivationOptions? options)
    {
        Calls.Add("ExecuteManyOptions");
        return new Result { Success = true };
    }

    public ComObjectCreationResult<T> Create<T>(string comAssemblyPath, string manifestPath, Func<T> factory, ComActivationOptions? options)
        where T : class
    {
        Calls.Add("Create1Options");
        return new ComObjectCreationResult<T> { Success = true };
    }

    public ComObjectCreationResult<T> Create<T>(ICollection<ComPathDescriptor> comPathDescriptors, Func<T> factory, ComActivationOptions? options)
        where T : class
    {
        Calls.Add("CreateManyOptions");
        return new ComObjectCreationResult<T> { Success = true };
    }

    public ComCreateResult<IComActivationScope> Activate(string comAssemblyPath, string manifestPath, ComActivationOptions? options = null)
    {
        Calls.Add("Activate1");
        return new ComCreateResult<IComActivationScope> { Success = true, Value = new FakeComActivationScope() };
    }

    public ComCreateResult<IComActivationScope> Activate(ICollection<ComPathDescriptor> comPathDescriptors, ComActivationOptions? options = null)
    {
        Calls.Add("ActivateMany");
        return new ComCreateResult<IComActivationScope> { Success = true, Value = new FakeComActivationScope() };
    }

    public Result Deactivate(IComActivationScope activationScope)
    {
        Calls.Add(nameof(Deactivate));
        return new Result { Success = true };
    }
}
