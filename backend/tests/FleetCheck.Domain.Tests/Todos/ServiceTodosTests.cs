using FleetCheck.Domain.Todos;

namespace FleetCheck.Domain.Tests.Todos;

/// <summary>specs/maintenance-and-usage.md, "Vehicle log", task 2, criterion 6: the to-do of the next service.</summary>
public class ServiceTodosTests
{
    private static readonly Guid _vehicle = Guid.NewGuid();
    private static readonly DateOnly _today = new(2026, 12, 14);
    private static readonly DateTimeOffset _now = new(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(31, null)]
    [InlineData(30, TodoPriority.Normal)]
    [InlineData(0, TodoPriority.Normal)]
    [InlineData(-1, TodoPriority.High)]
    public void ADateOpensOneFrom30DaysBefore(int days, TodoPriority? priority)
    {
        var next = new NextService(_today.AddDays(days), null);

        var todo = Reconcile(next, null, []).SingleOrDefault();

        Assert.Equal(priority, todo?.Priority);
        if (todo is not null)
        {
            Assert.Equal((TodoSource.Service, next.Date, null, null), (todo.Source, (DateOnly?)todo.DueDate, todo.DueOdometerKm, todo.ObligationCode));
            Assert.Empty(Reconcile(next, null, [todo]));
            Assert.Equal(TodoStatus.Open, todo.Status);
        }
    }

    [Theory]
    [InlineData(118_999, null)]
    [InlineData(119_000, TodoPriority.Normal)]
    [InlineData(119_999, TodoPriority.Normal)]
    [InlineData(120_000, TodoPriority.High)]
    public void AReadingOpensOneFrom1000KmBefore(int readingKm, TodoPriority? priority)
    {
        var next = new NextService(null, 120_000);

        var todo = Reconcile(next, readingKm, []).SingleOrDefault();

        Assert.Equal(priority, todo?.Priority);
        Assert.Equal(todo is null ? null : "Service due at 120,000 km for ABC123", todo?.Title);
        Assert.Empty(Reconcile(next, null, [])); // No reading yet: the limit waits.
    }

    [Theory]
    [InlineData(10, 100_000, "Service due 24 December 2026 for ABC123")]
    [InlineData(100, 119_500, "Service due at 120,000 km for ABC123")]
    [InlineData(10, 119_500, "Service due 24 December 2026 for ABC123")]
    [InlineData(10, 120_000, "Service due at 120,000 km for ABC123")] // The limit that has passed.
    [InlineData(-1, 120_000, "Service due 13 December 2026 for ABC123")]
    public void WithBothLimitsTheTitleNamesTheOneThatOpenedIt(int days, int readingKm, string title) =>
        Assert.Equal(title, Reconcile(new NextService(_today.AddDays(days), 120_000), readingKm, []).Single().Title);

    [Fact]
    public void AnOpenOneFollowsTheDayAndTheReading()
    {
        var next = new NextService(null, 120_000);
        var todo = Reconcile(next, 119_000, []).Single();

        Assert.Empty(Reconcile(next, 120_100, [todo], _today.AddDays(5)));

        Assert.Equal((TodoPriority.High, _today), (todo.Priority, todo.DueDate)); // Still the day it was opened.
    }

    [Fact]
    public void ANewerServiceClosesItAsDoneAndCanStartTheNext()
    {
        var first = Reconcile(new NextService(_today, null), null, []).Single();
        Assert.Empty(Reconcile(new NextService(_today.AddDays(365), null), null, [first]));
        Assert.Equal((TodoStatus.Done, null), (first.Status, first.CompletedBy));

        var second = Reconcile(new NextService(_today, null), null, []).Single();
        var third = Reconcile(new NextService(_today.AddDays(7), null), null, [second]).Single();
        Assert.Equal((TodoStatus.Done, TodoStatus.Open), (second.Status, third.Status));
    }

    [Fact]
    public void ANewerServiceWithNoNextOneClosesItToo()
    {
        var todo = Reconcile(new NextService(_today, null), null, []).Single();

        Assert.Empty(Reconcile(new NextService(null, null), null, [todo]));

        Assert.Equal(TodoStatus.Done, todo.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArchivedVehicleAndOneWithNoServiceLeftHaveNone(bool archived)
    {
        var next = new NextService(_today, null);
        var todo = Reconcile(next, null, []).Single();

        Assert.Empty(ServiceTodos.Reconcile(_vehicle, "ABC123", archived, archived ? next : null, null, [todo], _today, _now));

        Assert.Equal(TodoStatus.Dismissed, todo.Status);
    }

    [Fact]
    public void ClosedByHandItStaysClosedForThoseLimitsOnly()
    {
        var byKm = new NextService(null, 120_000);
        var todo = Reconcile(byKm, 119_500, []).Single();
        todo.Dismiss(Guid.NewGuid(), _now);

        Assert.Empty(Reconcile(byKm, 120_500, [todo], _today.AddDays(40)));
        Assert.Single(Reconcile(new NextService(null, 120_400), 120_000, [todo]));
        Assert.Single(Reconcile(new NextService(_today, 120_400), 120_000, [todo]));
    }

    [Fact]
    public void WithTheDateTakenOffItStartsAgainForTheReadingOnly()
    {
        var both = new NextService(_today.AddDays(10), 120_000);
        var byKm = new NextService(null, 120_000);

        var open = Reconcile(both, 119_500, []).Single();
        var again = Reconcile(byKm, 119_500, [open]).Single();
        Assert.Equal((TodoStatus.Done, TodoStatus.Open, _today), (open.Status, again.Status, again.DueDate)); // Not the date taken off.

        var closed = Reconcile(both, 119_500, []).Single();
        closed.MarkDone(Guid.NewGuid(), _now);
        Assert.Empty(Reconcile(both, 119_500, [closed]));
        Assert.Single(Reconcile(byKm, 119_500, [closed]));
    }

    private static IReadOnlyList<Todo> Reconcile(NextService? next, int? readingKm, IReadOnlyList<Todo> todos, DateOnly? today = null) =>
        ServiceTodos.Reconcile(_vehicle, "ABC123", false, next, readingKm, todos, today ?? _today, _now);
}
