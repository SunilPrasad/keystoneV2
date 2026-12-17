/** Matches the API's records in App.Api/Features/Home (REQ-HOME-001). Months "yyyy-MM", money in rupees. */
import { DealType } from '../deals/deals.models';

export type BrokerageZone = 'Poor' | 'Building' | 'Target' | 'Excellent';

export type WeekDay =
  'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

/** Section 1. Closed months are the year's months before the reporting month. */
export interface TillDate {
  monthTarget: number;
  workingDaysDone: number;
  workingDaysInMonth: number;
  weeklyOff: WeekDay | null;
  paceTarget: number;
  mtdDone: number;
  mtdPercentOfPace: number | null;
  mtdPending: number;
  ytdTarget: number;
  closedFrom: string | null;
  closedThrough: string | null;
  ytdDone: number;
  ytdPercent: number | null;
  ytdPending: number;
}

/** Section 2. */
export interface BrokerageTiles {
  monthNet: number;
  monthPercentOfTarget: number | null;
  /** Null when the month's target is ₹0. */
  zone: BrokerageZone | null;
  stillNeeded: number;
  dealsNeeded: number;
  planningNetPerDeal: number;
  workingDaysLeft: number;
  closedNet: number;
  closedTarget: number;
  closedVariance: number;
  yearTarget: number;
  monthsLeft: number;
  requiredRunRate: number;
  currentRunRate: number | null;
  requiredAboveCurrent: boolean;
  landing: number | null;
}

/** Sections 3 to 5: one month. Net and what follows from it are null after the reporting month. */
export interface BrokerageMonth {
  month: string;
  /** Null when the viewer may not see pay. */
  podPay: number | null;
  target: number;
  threshold: number;
  excellent: number;
  net: number | null;
  variance: number | null;
  percent: number | null;
  rented: number | null;
  zone: BrokerageZone | null;
  cumulativeTarget: number;
  cumulativeThreshold: number;
  cumulativeExcellent: number;
  cumulativeNet: number | null;
}

export interface BrokerageTotal {
  podPay: number | null;
  target: number;
  net: number;
  variance: number;
  percent: number | null;
  rented: number;
}

export interface DealMixRow {
  /** Null on the All row. */
  type: DealType | null;
  label: string;
  deals: number;
  net: number;
  averageNet: number | null;
}

export interface DealMix {
  types: DealMixRow[];
  all: DealMixRow;
  releaseDeals: number;
  releaseMarginGivenAway: number;
}

export interface Brokerage {
  financialYear: string;
  tillDate: TillDate;
  tiles: BrokerageTiles;
  months: BrokerageMonth[];
  total: BrokerageTotal;
  dealMix: DealMix;
}

export interface Home {
  currentMonth: string;
  /** The reporting month. */
  month: string;
  /** The months the reporting-month picker offers, newest first. */
  months: string[];
  teams: { id: string; name: string }[];
  teamId: string | null;
  /** Null when the viewer sees no team. */
  brokerage: Brokerage | null;
}
