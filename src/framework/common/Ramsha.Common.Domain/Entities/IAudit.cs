namespace Ramsha.Common.Domain;

/// <summary>
/// Marks an entity as soft-deletable via <see cref="DeletionDate"/> and <see cref="DeletedBy"/>.
/// </summary>
public interface ISoftDelete
{
    /// <summary>Gets or sets the identifier of the user who deleted the entity.</summary>
    string? DeletedBy { get; set; }

    /// <summary>Gets or sets the UTC timestamp when the entity was deleted.</summary>
    DateTime? DeletionDate { get; set; }
}

/// <summary>
/// Marks an entity as tracking last modification metadata.
/// </summary>
public interface IEntityModification
{
    /// <summary>Gets or sets the identifier of the user who last modified the entity.</summary>
    string? UpdatedBy { get; set; }

    /// <summary>Gets or sets the UTC timestamp when the entity was last modified.</summary>
    DateTime? LastUpdateDate { get; set; }
}

/// <summary>
/// Marks an entity as tracking creation metadata.
/// </summary>
public interface IEntityCreation
{
    /// <summary>Gets or sets the identifier of the user who created the entity.</summary>
    string? CreatedBy { get; set; }

    /// <summary>Gets or sets the UTC timestamp when the entity was created.</summary>
    DateTime CreationDate { get; set; }
}

/// <summary>
/// Combines creation and modification audit tracking contracts.
/// </summary>
public interface IAudit : IEntityCreation, IEntityModification
{
}
