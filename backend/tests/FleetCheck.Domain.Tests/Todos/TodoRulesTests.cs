using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Tests.Todos;

/// <summary>specs/todos.md, Demo v1, "From due items" (FR-R1, FR-R3), and the details decided while building task 4.</summary>
public class TodoRulesTests
{
    private static readonly Guid _vehicle = Guid.NewGuid();
    private static readonly Guid _person = Guid.NewGuid();
    private static readonly DateOnly _today = new(2026, 12, 12);
    private static readonly DateTimeOffset _now = new(2026, 12, 12, 1, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(DueItemStatus.DueSoon)]
    [InlineData(DueItemStatus.Overdue)]
    public void ADueSoonOrOverdueItemGetsOneOpenTodo(DueItemStatus status)
    {
        var todo = Assert.Single(Reconcile([Wof(status, new DateOnly(2027, 1, 5))], []));

        Assert.Equal(
            (TodoStatus.Open, TodoSource.DueItem, ObligationCode.Wof, "WoF due 5 January 2027 for ABC123", new DateOnly(2027, 1, 5), (int?)null),
            (todo.Status, todo.Source, todo.ObligationCode, todo.Title, todo.DueDate, todo.DueOdometerKm));
        Assert.Equal(_vehicle, todo.VehicleId);
    }

    [Theory]
    [InlineData(DueItemStatus.Ok)]
    [InlineData(DueItemStatus.MissingData)]
    public void AnItemThatIsNotDueGetsNoTodo(DueItemStatus status)
    {
        Assert.Empty(Reconcile([Wof(status, status == DueItemStatus.Ok ? new DateOnly(2027, 6, 1) : null)], []));
    }

    [Fact]
    public void RecalculatingAgainMakesNoSecondTodo()
    {
        var item = Wof(DueItemStatus.DueSoon, new DateOnly(2027, 1, 5));
        var todos = Reconcile([item], []).ToList();

        Assert.Empty(Reconcile([item], todos));
        Assert.Equal(TodoStatus.Open, Assert.Single(todos).Status);
    }

    [Fact]
    public void ADistanceOnlyItemIsDueTodayAndKeepsThatDay()
    {
        var todo = Assert.Single(Reconcile([Ruc(DueItemStatus.DueSoon, 250_000)], []));

        Assert.Equal(("RUC due at 250,000 km for ABC123", _today, (int?)250_000), (todo.Title, todo.DueDate, todo.DueOdometerKm));

        // A day later it is still due on the day it was opened.
        TodoRules.Reconcile(_vehicle, "ABC123", false, [Ruc(DueItemStatus.Overdue, 250_000)], [todo], _today.AddDays(1), _now);
        Assert.Equal(_today, todo.DueDate);
    }

    [Theory]
    [InlineData(ObligationCode.Rego, DueItemStatus.Overdue, TodoPriority.High)]
    [InlineData(ObligationCode.Wof, DueItemStatus.Overdue, TodoPriority.High)]
    [InlineData(ObligationCode.Cof, DueItemStatus.Overdue, TodoPriority.High)]
    [InlineData(ObligationCode.Ruc, DueItemStatus.Overdue, TodoPriority.Normal)] // Overdue RUC is not "not road legal".
    [InlineData(ObligationCode.Wof, DueItemStatus.DueSoon, TodoPriority.Normal)]
    public void PriorityIsHighOnlyWhenTheItemMakesTheVehicleNotRoadLegal(ObligationCode obligation, DueItemStatus status, TodoPriority expected)
    {
        var item = obligation == ObligationCode.Ruc ? Ruc(status, 250_000) : Item(Rule(obligation), status, new DateOnly(2026, 12, 1), null);

        Assert.Equal(expected, Assert.Single(Reconcile([item], [])).Priority);
    }

    [Fact]
    public void WhenTheItemChangesTheSameOpenTodoFollowsIt()
    {
        var todo = Assert.Single(Reconcile([Wof(DueItemStatus.DueSoon, new DateOnly(2026, 12, 20))], []));

        // Overdue, and the plate changed.
        Assert.Empty(TodoRules.Reconcile(_vehicle, "XYZ789", false, [Wof(DueItemStatus.Overdue, new DateOnly(2026, 12, 20))], [todo], _today, _now));
        Assert.Equal((TodoStatus.Open, TodoPriority.High, "WoF due 20 December 2026 for XYZ789"), (todo.Status, todo.Priority, todo.Title));

        // A new due date, still due soon.
        Assert.Empty(Reconcile([Wof(DueItemStatus.DueSoon, new DateOnly(2027, 1, 2))], [todo]));
        Assert.Equal((new DateOnly(2027, 1, 2), TodoPriority.Normal), (todo.DueDate, todo.Priority));
    }

    [Fact]
    public void AnItemMetByARecordClosesItsTodoAsDoneBySystem()
    {
        var todo = Assert.Single(Reconcile([Wof(DueItemStatus.Overdue, new DateOnly(2026, 12, 1))], []));

        Assert.Empty(Reconcile([Wof(DueItemStatus.Ok, new DateOnly(2027, 12, 1))], [todo]));

        Assert.Equal((TodoStatus.Done, (Guid?)null, (DateTimeOffset?)_now), (todo.Status, todo.CompletedBy, todo.CompletedAt));
    }

    [Fact]
    public void AnItemThatStopsApplyingOrMissesDataDismissesItsTodo()
    {
        var gone = Assert.Single(Reconcile([Ruc(DueItemStatus.DueSoon, 250_000)], []));
        var missing = Assert.Single(Reconcile([Wof(DueItemStatus.DueSoon, new DateOnly(2027, 1, 5))], []));

        // The RUC no longer applies (the fuel type changed) and the WoF has lost its data.
        Reconcile([Wof(DueItemStatus.MissingData, null)], [gone, missing]);

        Assert.Equal((TodoStatus.Dismissed, (Guid?)null), (gone.Status, gone.CompletedBy));
        Assert.Equal((TodoStatus.Dismissed, (Guid?)null), (missing.Status, missing.CompletedBy));
    }

    [Fact]
    public void AnArchivedVehicleGetsNoTodosAndItsOpenOnesAreDismissed()
    {
        var item = Wof(DueItemStatus.Overdue, new DateOnly(2026, 12, 1));
        var todo = Assert.Single(Reconcile([item], []));

        Assert.Empty(TodoRules.Reconcile(_vehicle, "ABC123", true, [item], [todo], _today, _now));
        Assert.Equal(TodoStatus.Dismissed, todo.Status);
        Assert.Empty(TodoRules.Reconcile(_vehicle, "ABC123", true, [item], [todo], _today, _now));
    }

    [Fact]
    public void ADismissedTodoIsNotReopenedForTheSameDueDate()
    {
        var item = Wof(DueItemStatus.DueSoon, new DateOnly(2027, 1, 5));
        var todo = Assert.Single(Reconcile([item], []));
        todo.Dismiss(_person, _now);

        // Overdue a month later, same due date: still dismissed, no new to-do.
        Assert.Empty(Reconcile([Wof(DueItemStatus.Overdue, new DateOnly(2027, 1, 5))], [todo]));
        Assert.Equal(TodoStatus.Dismissed, todo.Status);
    }

    [Fact]
    public void ATodoMarkedDoneByHandWhileStillDueStaysClosedForItsLimit()
    {
        var item = Ruc(DueItemStatus.DueSoon, 250_000);
        var todo = Assert.Single(Reconcile([item], []));
        todo.MarkDone(_person, _now);

        Assert.Empty(Reconcile([item], [todo]));
    }

    [Fact]
    public void ANewLimitAfterAClosedTodoMakesANewOne()
    {
        var todo = Assert.Single(Reconcile([Ruc(DueItemStatus.DueSoon, 250_000)], []));
        todo.Dismiss(_person, _now);

        var next = Assert.Single(Reconcile([Ruc(DueItemStatus.DueSoon, 260_000)], [todo]));

        Assert.Equal(("RUC due at 260,000 km for ABC123", TodoStatus.Open), (next.Title, next.Status));
    }

    [Fact]
    public void ATodoTheSystemClosedDoesNotHoldBackANewOneForTheSameLimit()
    {
        // The RUC stopped applying (dismissed by the system) and applies again at the same end reading.
        var item = Ruc(DueItemStatus.DueSoon, 250_000);
        var todo = Assert.Single(Reconcile([item], []));
        Reconcile([], [todo]);

        Assert.Equal(TodoStatus.Open, Assert.Single(Reconcile([item], [todo])).Status);
    }

    [Fact]
    public void OnlyAnOpenTodoCanBeClosed()
    {
        var todo = Assert.Single(Reconcile([Wof(DueItemStatus.DueSoon, new DateOnly(2027, 1, 5))], []));
        todo.MarkDone(_person, _now);

        Assert.Equal((TodoStatus.Done, (Guid?)_person), (todo.Status, todo.CompletedBy));
        Assert.Throws<InvalidOperationException>(() => todo.Dismiss(_person, _now));
        Assert.Throws<InvalidOperationException>(() => todo.MarkDone(_person, _now));
    }

    private static IReadOnlyList<Todo> Reconcile(IReadOnlyList<DueItemResult> items, IReadOnlyList<Todo> todos) =>
        TodoRules.Reconcile(_vehicle, "ABC123", false, items, todos, _today, _now);

    private static DueItemResult Wof(DueItemStatus status, DateOnly? dueDate) => Item(ComplianceRules.NzWof, status, dueDate, null);

    private static DueItemResult Ruc(DueItemStatus status, int endKm) => Item(ComplianceRules.NzRuc, status, null, endKm);

    private static DueItemResult Item(ComplianceRule rule, DueItemStatus status, DateOnly? dueDate, int? dueKm) =>
        new(rule, status, dueDate, dueKm, "Reason.", status == DueItemStatus.MissingData ? "fact" : null);

    private static ComplianceRule Rule(ObligationCode obligation) =>
        ComplianceRules.All.First(r => r.Obligation == obligation && r.Code.StartsWith("nz.", StringComparison.Ordinal));
}
