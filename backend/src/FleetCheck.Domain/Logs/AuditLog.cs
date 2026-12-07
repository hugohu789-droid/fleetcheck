using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Logs;

/// <summary>What happened to the entity an audit row is about (SPEC FR-L1).</summary>
public enum AuditAction
{
    Created,
    Updated,
    Deleted,
}

/// <summary>Which table the acting user of an audit row is in.</summary>
public enum ActorKind
{
    /// <summary>An organisation's user (<c>app_user</c>).</summary>
    AppUser,

    /// <summary>A platform user, the Super Admin (<c>platform_user</c>).</summary>
    PlatformUser,
}

/// <summary>
/// One create, update or delete of business data (SPEC FR-L1): when, what, which entity, and who. Written only by
/// the audit interceptor in Infrastructure, in the same save as the change; never by a feature.
/// </summary>
public abstract class AuditLogEntryBase : Entity, ILogEntry
{
    protected AuditLogEntryBase(DateTimeOffset occurredAt, AuditAction action, string entityType, Guid entityId, Guid? actedBy, ActorKind? actedByKind)
    {
        if (string.IsNullOrWhiteSpace(entityType))
        {
            throw new ArgumentException("An audit row names the entity's table.", nameof(entityType));
        }

        // A user and the table it is in go together: both, or neither (a job or seed data).
        if ((actedBy is null) != (actedByKind is null))
        {
            throw new ArgumentException("The acting user and its kind are both given, or neither.", nameof(actedByKind));
        }

        OccurredAt = occurredAt;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        ActedBy = actedBy;
        ActedByKind = actedByKind;
    }

    // For EF Core, which sets the stored values.
    protected AuditLogEntryBase()
    {
        EntityType = null!; // Set by EF Core from the stored row.
    }

    public DateTimeOffset OccurredAt { get; private set; }

    public AuditAction Action { get; private set; }

    /// <summary>The entity's table, e.g. <c>app_user</c>.</summary>
    public string EntityType { get; private set; }

    public Guid EntityId { get; private set; }

    /// <summary>The signed-in user who made the change; null for a background job or seed data.</summary>
    public Guid? ActedBy { get; private set; }

    public ActorKind? ActedByKind { get; private set; }
}

/// <summary>One changed field of an audit row, with its old and new values as text.</summary>
public abstract class AuditLogFieldBase : Entity, ILogEntry
{
    protected AuditLogFieldBase(string field, string? oldValue, string? newValue, bool valuesHidden)
    {
        if (string.IsNullOrWhiteSpace(field))
        {
            throw new ArgumentException("A changed field has a name.", nameof(field));
        }

        // A hidden field (a password or token hash) is listed as changed and never holds a value (SPEC FR-L1).
        if (valuesHidden && (oldValue is not null || newValue is not null))
        {
            throw new ArgumentException("A hidden field's values are never recorded.", nameof(valuesHidden));
        }

        Field = field;
        OldValue = oldValue;
        NewValue = newValue;
        ValuesHidden = valuesHidden;
    }

    // For EF Core, which sets the stored values.
    protected AuditLogFieldBase()
    {
        Field = null!; // Set by EF Core from the stored row.
    }

    /// <summary>The column's name.</summary>
    public string Field { get; private set; }

    public string? OldValue { get; private set; }

    public string? NewValue { get; private set; }

    public bool ValuesHidden { get; private set; }
}

/// <summary>A change to an organisation's own data: <c>audit_log</c>, tenant-owned.</summary>
public sealed class AuditLogEntry : AuditLogEntryBase, ITenantOwned
{
    private readonly List<AuditLogField> _fields = [];

    public AuditLogEntry(DateTimeOffset occurredAt, AuditAction action, string entityType, Guid entityId, Guid? actedBy, ActorKind? actedByKind)
        : base(occurredAt, action, entityType, entityId, actedBy, actedByKind)
    {
    }

    // For EF Core, which sets the stored values.
    private AuditLogEntry()
    {
    }

    public Guid TenantId { get; private set; }

    public IReadOnlyList<AuditLogField> Fields => _fields;

    public void AddField(string field, string? oldValue, string? newValue, bool valuesHidden) =>
        _fields.Add(new AuditLogField(field, oldValue, newValue, valuesHidden));
}

/// <summary>A changed field of an <see cref="AuditLogEntry"/>: <c>audit_log_field</c>, tenant-owned.</summary>
public sealed class AuditLogField : AuditLogFieldBase, ITenantOwned
{
    internal AuditLogField(string field, string? oldValue, string? newValue, bool valuesHidden)
        : base(field, oldValue, newValue, valuesHidden)
    {
    }

    // For EF Core, which sets the stored values.
    private AuditLogField()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AuditLogId { get; private set; }
}

/// <summary>A change to data that belongs to no organisation: <c>platform_audit_log</c>.</summary>
public sealed class PlatformAuditLogEntry : AuditLogEntryBase
{
    private readonly List<PlatformAuditLogField> _fields = [];

    public PlatformAuditLogEntry(DateTimeOffset occurredAt, AuditAction action, string entityType, Guid entityId, Guid? actedBy, ActorKind? actedByKind)
        : base(occurredAt, action, entityType, entityId, actedBy, actedByKind)
    {
    }

    // For EF Core, which sets the stored values.
    private PlatformAuditLogEntry()
    {
    }

    public IReadOnlyList<PlatformAuditLogField> Fields => _fields;

    public void AddField(string field, string? oldValue, string? newValue, bool valuesHidden) =>
        _fields.Add(new PlatformAuditLogField(field, oldValue, newValue, valuesHidden));
}

/// <summary>A changed field of a <see cref="PlatformAuditLogEntry"/>: <c>platform_audit_log_field</c>.</summary>
public sealed class PlatformAuditLogField : AuditLogFieldBase
{
    internal PlatformAuditLogField(string field, string? oldValue, string? newValue, bool valuesHidden)
        : base(field, oldValue, newValue, valuesHidden)
    {
    }

    // For EF Core, which sets the stored values.
    private PlatformAuditLogField()
    {
    }

    public Guid PlatformAuditLogId { get; private set; }
}
