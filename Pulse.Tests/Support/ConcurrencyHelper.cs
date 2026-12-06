namespace Pulse.Tests.Support;

public static class ConcurrencyHelper
{
    public static async Task<T[]> RunAsync<T>(int count, Func<int, Task<T>> action)
    {
        using var gate = new Barrier(count);
        var tasks = Enumerable.Range(0, count).Select(i => Task.Run(async () =>
        {
            gate.SignalAndWait();
            return await action(i);
        })).ToArray();

        return await Task.WhenAll(tasks);
    }

    public static async Task RunAsync(int count, Func<int, Task> action)
    {
        await RunAsync(count, async i =>
        {
            await action(i);
            return 0;
        });
    }
}
