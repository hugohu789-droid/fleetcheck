using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Todos;

namespace FleetCheck.Domain.Tests.Todos;

/// <summary>specs/vehicles.md, "Driver licences and their reminder", criteria 2 and 3: the status and its to-do.</summary>
public class LicenceTodosTests
{
    private static readonly DateOnly _today = new(2026, 12, 14);
    private static readonly DateTimeOffset _now = new(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("2027-06-15", LicenceStatus.Ok)]
    [InlineData("2027-06-14", LicenceStatus.Renewable)] // 6 months to the day.
    [InlineData("2027-02-13", LicenceStatus.Renewable)] // 61 days.
    [InlineData("2027-02-12", LicenceStatus.DueSoon)] // 60 days.
    [InlineData("2026-12-14", LicenceStatus.DueSoon)] // The day itself is still valid.
    [InlineData("2026-12-13", LicenceStatus.Overdue)]
    [InlineData(null, LicenceStatus.None)]
    public void TheStatusChangesOnTheDay(string? expiresOn, LicenceStatus status) =>
        Assert.Equal(status, DriverLicence.StatusOf(Date(expiresOn), _today));

    [Fact]
    public void ALicenceCanBeRenewedFromTheSameDay6MonthsBeforeInEveryMonth()
    {
        // Months differ in length, so the limit counted forward from today is compared with the one counted back.
        for (var date = new DateOnly(2027, 1, 1); date < new DateOnly(2029, 1, 1); date = date.AddDays(1))
        {
            var from = date.AddMonths(-DriverLicence.RenewableMonths);
            Assert.Equal(LicenceStatus.Renewable, DriverLicence.StatusOf(date, from));
            Assert.Equal(LicenceStatus.Ok, DriverLicence.StatusOf(date, from.AddDays(-1)));
        }
    }

    [Theory]
    [InlineData("2027-06-15", null, null)]
    [InlineData("2027-06-14", TodoPriority.Low, "Driver licence of Mia Tane expires on 14 June 2027")]
    [InlineData("2027-02-05", TodoPriority.Normal, "Driver licence of Mia Tane expires on 5 February 2027")]
    [InlineData("2026-12-13", TodoPriority.High, "Driver licence of Mia Tane expired on 13 December 2026")]
    [InlineData(null, null, null)]
    public void EachStatusHasItsToDo(string? expiresOn, TodoPriority? priority, string? title)
    {
        var driver = Driver(expiresOn);

        var todo = Reconcile(driver, []).SingleOrDefault();

        Assert.Equal((priority, title), (todo?.Priority, todo?.Title));
        if (todo is not null)
        {
            Assert.Equal((TodoSource.DriverLicence, Date(expiresOn)), (todo.Source, (DateOnly?)todo.DueDate));
            Assert.Equal((null, null, null), (todo.VehicleId, todo.ObligationCode, todo.DueOdometerKm));
            Assert.Empty(Reconcile(driver, [todo])); // The same date makes no second one.
            Assert.Equal(TodoStatus.Open, todo.Status);
        }
    }

    [Fact]
    public void AnOpenOneFollowsTheDayTheDateAndTheName()
    {
        var driver = Driver("2027-06-01");
        var todo = Reconcile(driver, []).Single();

        Assert.Empty(Reconcile(driver, [todo], new DateOnly(2027, 5, 1)));
        Assert.Equal(TodoPriority.Normal, todo.Priority);
        Assert.Empty(Reconcile(driver, [todo], new DateOnly(2027, 6, 2)));
        Assert.Equal(TodoPriority.High, todo.Priority);

        driver.SetLicence(new DateOnly(2027, 6, 10)); // Later, and still within 6 months.
        driver.Rename("Mia Brown");
        Assert.Empty(Reconcile(driver, [todo]));
        Assert.Equal(
            (TodoStatus.Open, TodoPriority.Low, new DateOnly(2027, 6, 10), "Driver licence of Mia Brown expires on 10 June 2027"),
            (todo.Status, todo.Priority, todo.DueDate, todo.Title));
    }

    [Fact]
    public void ADateTwoYearsAwayClosesItAsDoneAndClearingTheDateDismissesIt()
    {
        var driver = Driver("2026-12-20");
        var renewed = Reconcile(driver, []).Single();
        driver.SetLicence(_today.AddYears(2));
        Assert.Empty(Reconcile(driver, [renewed]));
        Assert.Equal((TodoStatus.Done, null), (renewed.Status, renewed.CompletedBy));

        driver.SetLicence(_today);
        var cleared = Reconcile(driver, [renewed]).Single();
        driver.SetLicence(null);
        Assert.Empty(Reconcile(driver, [renewed, cleared]));
        Assert.Equal(TodoStatus.Dismissed, cleared.Status);
    }

    [Fact]
    public void ClosedByHandItStaysClosedUntilTheStatusOrTheDateChanges()
    {
        var driver = Driver("2027-06-01");
        var todo = Reconcile(driver, []).Single();
        todo.Dismiss(Guid.NewGuid(), _now);

        Assert.Empty(Reconcile(driver, [todo], new DateOnly(2027, 4, 1))); // 61 days before: still only renewable.
        var dueSoon = Reconcile(driver, [todo], new DateOnly(2027, 4, 2)).Single();
        dueSoon.MarkDone(Guid.NewGuid(), _now);
        Assert.Empty(Reconcile(driver, [todo, dueSoon], new DateOnly(2027, 6, 1)));
        Assert.Equal(TodoPriority.High, Reconcile(driver, [todo, dueSoon], new DateOnly(2027, 6, 2)).Single().Priority);

        driver.SetLicence(new DateOnly(2027, 6, 2));
        Assert.Single(Reconcile(driver, [todo, dueSoon]));
    }

    [Fact]
    public void ArchivingTheDriverDismissesItAndRestoringBringsItBack()
    {
        var driver = Driver("2026-12-20");
        var todo = Reconcile(driver, []).Single();

        driver.Archive();
        Assert.Empty(Reconcile(driver, [todo]));
        Assert.Equal(TodoStatus.Dismissed, todo.Status);
        Assert.NotNull(driver.LicenceExpiresOn);

        driver.Restore();
        Assert.Single(Reconcile(driver, [todo]));
    }

    private static DateOnly? Date(string? date) => date is null ? null : DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);

    private static Driver Driver(string? expiresOn)
    {
        var driver = new Driver("Mia Tane");
        driver.SetLicence(Date(expiresOn));
        return driver;
    }

    private static IReadOnlyList<Todo> Reconcile(Driver driver, IReadOnlyList<Todo> todos, DateOnly? today = null) =>
        LicenceTodos.Reconcile(driver, todos, today ?? _today, _now);
}
