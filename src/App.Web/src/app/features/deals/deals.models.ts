/** Matches the API's records in App.Api/Features/Deals (REQ-DEAL-001). Months "yyyy-MM", dates "yyyy-MM-dd", money in rupees. */
export type DealType = 'DirectPortfolio' | 'DirectOpenMarket' | 'Intake' | 'Release' | 'Service';

export interface Deal {
  id: string;
  dealDate: string;
  property: string;
  renter: string | null;
  type: DealType;
  typeLabel: string;
  gross: number;
  sharePercent: number;
  net: number;
  closedByMemberId: string;
  closedByName: string;
  podId: string;
  podName: string;
  coordinatorMemberId: string | null;
  coordinatorName: string | null;
  canChange: boolean;
}

export interface DealTotals {
  netBrokerage: number;
  dealsRented: number;
  /** Null when there are no deals. */
  averageNet: number | null;
}

export interface PodDeals {
  podId: string;
  podName: string;
  netBrokerage: number;
  dealsRented: number;
  target: number;
}

export interface DealTypeOption {
  type: DealType;
  label: string;
  defaultSharePercent: number;
}

export interface DealPerson {
  memberId: string;
  name: string;
  podName: string | null;
  /** REQ-SETUP-008 AC-5: a label only. */
  designation: string | null;
}

/** "Sana · Sales Coordinator · Pod A": name, then designation and pod when there are any. */
export function personText(person: DealPerson): string {
  return [person.name, person.designation, person.podName].filter(Boolean).join(' · ');
}

/** What the log-deal form offers; null when deals can't be logged for the month shown. */
export interface DealFormOptions {
  firstDay: string;
  today: string;
  types: DealTypeOption[];
  closers: DealPerson[];
  coordinators: DealPerson[];
}

export interface Deals {
  currentMonth: string;
  month: string;
  editable: boolean;
  teams: { id: string; name: string }[];
  teamId: string | null;
  totals: DealTotals;
  pods: PodDeals[];
  deals: Deal[];
  form: DealFormOptions | null;
}

/** What the form sends. A null share uses the type's default. */
export interface DealRequest {
  dealDate: string;
  property: string;
  renter: string | null;
  type: DealType;
  gross: number;
  sharePercent: number | null;
  closedByMemberId: string;
  coordinatorMemberId: string | null;
}
