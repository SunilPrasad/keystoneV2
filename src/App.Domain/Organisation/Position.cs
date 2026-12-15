namespace App.Domain.Organisation;

/// <summary>Where a member sits in a team.</summary>
public enum Position
{
    /// <summary>Optional, over all pods of a team; has no pod.</summary>
    SeniorManager,

    /// <summary>Exactly one per pod; counts in Pod Pay.</summary>
    Manager,

    /// <summary>One or more per pod; counts in Pod Pay.</summary>
    SalesExecutive,

    /// <summary>Sales support; not in Pod Pay or the target.</summary>
    SalesCoordinator,
}