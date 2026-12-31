namespace TrafficControlSystem.Contracts;

public abstract class AuditableEntity : BaseEntity, IAuditableEntity, ISoftDelete
{
    public int CreatedBy { get; set; }
    /// <summary>When the server received the record (UTC).</summary>
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public int LastModifiedBy { get; set; }
    public DateTime? LastModifiedOn { get; set; }
    public DateTime? DeletedOn { get; set; }
    public int DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
}
