namespace TwinCourse.Contract.Tests;

public static class Eventually
{
    public static async Task Equal<T>(T expected, Func<Task<T>> read, int timeoutSeconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        T actual;
        do
        {
            actual = await read();
            if (EqualityComparer<T>.Default.Equals(expected, actual))
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        while (DateTime.UtcNow < deadline);

        Assert.Equal(expected, actual);
    }
}
