using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Tests.Todos;

/// <summary>specs/maintenance-and-usage.md, "Vehicle log", task 1: the to-do of a failed WoF or CoF.</summary>
public class FailedInspectionTodosTests
{
    private static readonly Guid _vehicle = Guid.NewGuid();
    private static readonly DateOnly _day = new(2026, 12, 12);
    private static readonly DateTimeOffset _now = new(2026, 12, 12, 1, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ObligationCode.Wof, "WoF failed on 12 December 2026 for ABC123")]
    [InlineData(ObligationCode.Cof, "CoF failed on 12 December 2026 for ABC123")]
    public void AFailureGetsOneOpenTodoOfHighPriority(ObligationCode code, string title)
    {
        var todo = Assert.Single(Reconcile([Failed(_day, code)], []));

        Assert.Equal(
            (TodoStatus.Open, TodoSource.FailedInspection, TodoPriority.High, code, title, _day, (int?)null),
            (todo.Status, todo.Source, todo.Priority, todo.ObligationCode, todo.Title, todo.DueDate, todo.DueOdometerKm));
        Assert.Empty(Reconcile([Failed(_day, code)], [todo]));
        Assert.Equal(TodoStatus.Open, todo.Status);
    }

    [Fact]
    public void AnotherFailureUpdatesTheSameTodoAndAnEarlierOneDoesNot()
    {
        var todo = Assert.Single(Reconcile([Failed(_day)], []));

        Assert.Empty(Reconcile([Failed(_day), Failed(_day.AddDays(3))], [todo]));
        Assert.Equal("WoF failed on 15 December 2026 for ABC123", todo.Title);
        Assert.Empty(Reconcile([Failed(_day), Failed(_day.AddDays(3)), Failed(_day.AddDays(-9))], [todo]));
        Assert.Equal(_day.AddDays(3), todo.DueDate);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void APassOnThatDayOrLaterClosesIt(int days, bool closes)
    {
        var todo = Assert.Single(Reconcile([Failed(_day)], []));
        InspectionFacts[] inspections = [Failed(_day), new(ObligationCode.Wof, _day.AddDays(days), false, _now)];

        Assert.Empty(Reconcile(inspections, [todo]));

        Assert.Equal((closes ? TodoStatus.Done : TodoStatus.Open, (Guid?)null), (todo.Status, todo.CompletedBy));
        Assert.Equal(closes ? 0 : 1, Reconcile(inspections, []).Count);
    }

    [Fact]
    public void APassOfTheOtherInspectionDoesNotCloseIt()
    {
        var todo = Assert.Single(Reconcile([Failed(_day)], []));

        Assert.Empty(Reconcile([Failed(_day), new(ObligationCode.Cof, _day, false, _now)], [todo]));

        Assert.Equal(TodoStatus.Open, todo.Status);
    }

    [Fact]
    public void ClosedByAPersonItStaysClosedUntilANewFailureAlsoOneOfTheSameDay()
    {
        var todo = Assert.Single(Reconcile([Failed(_day)], []));
        todo.MarkDone(Guid.NewGuid(), _now.AddHours(1));

        Assert.Empty(Reconcile([Failed(_day)], [todo]));
        var again = Assert.Single(Reconcile([Failed(_day), Failed(_day, entered: _now.AddHours(2))], [todo]));

        Assert.Equal((TodoStatus.Open, _day), (again.Status, again.DueDate));
    }

    [Theory]
    [InlineData(-2)] // One forgotten, of an earlier day.
    [InlineData(-380)] // The closed one had a mistyped date, a year too late.
    public void ClosedByAPersonAFailureOfAnEarlierDayEnteredAfterThatOpensOneUntilItsOwnPass(int days)
    {
        var closed = Assert.Single(Reconcile([Failed(_day)], []));
        closed.MarkDone(Guid.NewGuid(), _now.AddHours(1));
        var earlier = Failed(_day.AddDays(days), entered: _now.AddHours(2));

        var again = Assert.Single(Reconcile([Failed(_day), earlier], [closed]));

        // It is about the one entered since, and stays so when the vehicle is calculated again.
        Assert.Empty(Reconcile([Failed(_day), earlier], [closed, again]));
        Assert.Equal((TodoStatus.Open, earlier.IssuedOn), (again.Status, again.DueDate));

        var pass = new InspectionFacts(ObligationCode.Wof, earlier.IssuedOn.AddDays(1), false, _now.AddHours(3));
        Assert.Empty(Reconcile([Failed(_day), earlier, pass], [closed, again]));
        Assert.Equal(TodoStatus.Done, again.Status);
    }

    [Fact]
    public void AnArchivedVehicleGetsNoneAndItsOpenOneIsDismissed()
    {
        var todo = Assert.Single(Reconcile([Failed(_day)], []));

        Assert.Empty(Reconcile([Failed(_day)], [todo], archived: true));

        Assert.Equal(TodoStatus.Dismissed, todo.Status);
        Assert.Single(Reconcile([Failed(_day)], [todo])); // Back from the archive, it is still failed.
    }

    [Theory]
    [InlineData(ObligationCode.Wof, ObligationCode.Cof)]
    [InlineData(ObligationCode.Cof, ObligationCode.Wof)]
    public void WhenTheVehicleNowNeedsTheOtherInspectionItIsDismissed(ObligationCode failed, ObligationCode now)
    {
        var todo = Assert.Single(Reconcile([Failed(_day, failed)], []));

        Assert.Empty(Reconcile([Failed(_day, failed)], [todo], applying: [now, ObligationCode.Rego]));

        Assert.Equal((TodoStatus.Dismissed, (Guid?)null), (todo.Status, todo.CompletedBy));
        Assert.Single(Reconcile([Failed(_day, failed)], [todo], applying: [failed])); // Changed back, it is still failed.
    }

    [Fact]
    public void WithNeitherInspectionApplyingItStaysOpen()
    {
        var todo = Assert.Single(Reconcile([Failed(_day)], []));

        Assert.Empty(Reconcile([Failed(_day)], [todo], applying: [ObligationCode.Rego]));

        Assert.Equal(TodoStatus.Open, todo.Status);
    }

    private static InspectionFacts Failed(DateOnly day, ObligationCode code = ObligationCode.Wof, DateTimeOffset? entered = null) =>
        new(code, day, true, entered ?? _now);

    private static IReadOnlyList<Todo> Reconcile(
        IReadOnlyList<InspectionFacts> inspections, IReadOnlyList<Todo> todos, bool archived = false, ObligationCode[]? applying = null) =>
        FailedInspectionTodos.Reconcile(_vehicle, "ABC123", archived, applying ?? [ObligationCode.Wof, ObligationCode.Cof], inspections, todos, _now);
}
