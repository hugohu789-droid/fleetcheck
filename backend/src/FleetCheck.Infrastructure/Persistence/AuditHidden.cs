using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Marks a property whose values the audit log never records, such as a password or token hash (SPEC FR-L1): a
/// change to it is listed as changed, with no old or new value. Architecture.Tests/Model fails a hash- or
/// secret-like column left unmarked.
/// </summary>
public static class AuditHidden
{
    public const string Annotation = "FleetCheck:AuditHidden";

    public static PropertyBuilder<T> IsAuditHidden<T>(this PropertyBuilder<T> property) =>
        property.HasAnnotation(Annotation, true);

    public static bool IsAuditHidden(this IReadOnlyProperty property) =>
        property.FindAnnotation(Annotation)?.Value is true;
}
