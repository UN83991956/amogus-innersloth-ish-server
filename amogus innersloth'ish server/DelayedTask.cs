using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

public class DelayedTask : IDisposable
{
    DelayedTask(float delay, Action action)
    {
        Task.Run(async () =>
        {
            await Task.Delay((int)(delay * 1000));
            if (_disposed) return;
            action();
            Dispose();
        });
    }
    public static DelayedTask Do(float delay, Action action)
    {
        return new(delay, action);
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        GC.SuppressFinalize(this);
    }
    public bool _disposed = false;
}