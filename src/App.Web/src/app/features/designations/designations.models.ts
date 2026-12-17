/** Matches the API's records in App.Api/Features/Designations (REQ-SETUP-008). */
export interface Designation {
  id: string;
  name: string;
  /** How many people in the company have it, for the delete confirmation (AC-4). */
  people: number;
}

export interface Designations {
  designations: Designation[];
}
