namespace App.Domain.Organisation;

public static class PositionRules
{
    /// <summary>A Senior Manager sits over the whole team; every other position belongs to a pod.</summary>
    public static bool RequiresPod(Position position) => position != Position.SeniorManager;

    /// <summary>Pod Pay is the fixed pay of the pod's Manager and Sales Executives only.</summary>
    public static bool CountsInPodPay(Position position) =>
        position is Position.Manager or Position.SalesExecutive;
}