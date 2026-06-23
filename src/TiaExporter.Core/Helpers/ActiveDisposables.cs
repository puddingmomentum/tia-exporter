using System.Collections.Concurrent;

namespace TiaExporter.Core.Helpers;

public static class ActiveDisposables
{
    private static readonly ConcurrentBag<IDisposable> _items = [];

    public static void Register(IDisposable disposable)
    {
        _items.Add(disposable);
    }

    public static void DisposeAll()
    {
        var count = 0;
        while (_items.TryTake(out var item))
        {
            item.Dispose();
            count++;
        }
    }
}
