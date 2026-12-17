namespace App.Api.Features.Designations;

/// <summary>Team setup › Designations (REQ-SETUP-008), in name order.</summary>
public sealed record DesignationsResponse(IReadOnlyList<DesignationResponse> Designations);

/// <summary>People is how many people have the designation, for the delete confirmation (AC-4).</summary>
public sealed record DesignationResponse(Guid Id, string Name, int People);

/// <summary>Add or rename a designation.</summary>
public sealed record DesignationRequest(string? Name);