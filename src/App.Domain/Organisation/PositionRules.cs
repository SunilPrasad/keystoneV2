namespace App.Domain.Organisation;

public static class PositionRules
{
    /// <summary>A Senior Manager sits over the whole team; every other position belongs to a pod.</summary>
    public static bool RequiresPod(Position position) => position != Position.SeniorManager;

    /// <summary>
    /// Pre-fill for the "In Pod Pay" and "Can close deals" ticks (REQ-SETUP-003): on for the ASM and SEs. The ticks
    /// themselves decide; this is only the starting value.
    /// </summary>
    public static bool InPodPayByDefault(Position position) =>
        position is Position.Manager or Position.SalesExecutive;

    public static bool CanCloseDealsByDefault(Position position) => InPodPayByDefault(position);

    /// <summary>The words shown on screens (glossary): Senior Manager, ASM, SE, SC.</summary>
    public static string Label(Position position) => position switch
    {
        Position.SeniorManager => "Senior Manager",
        Position.Manager => "ASM",
        Position.SalesExecutive => "SE",
        Position.SalesCoordinator => "SC",
        _ => position.ToString(),
    };
}