/** Matches the API's records in App.Api/Features/Plan (REQ-PLAN-001). Months are "yyyy-MM"; money is in rupees. */
export interface TargetZones {
  buildingFrom: number;
  targetFrom: number;
  excellentFrom: number;
}

export interface PodTarget {
  podId: string;
  podName: string;
  asmName: string | null;
  /** Null when the viewer may not see pay. */
  podPay: number | null;
  computed: number;
  override: number | null;
  used: number;
  zones: TargetZones;
  canSet: boolean;
  warnings: string[];
}

export interface TeamTarget {
  computed: number;
  override: number | null;
  used: number;
  canSet: boolean;
}

export interface TargetSettingsChange {
  fromMonth: string;
  targetMultiple: number;
  buildingFrom: number;
  excellentFrom: number;
  planningNetPerDeal: number;
}

export interface TargetSettings {
  targetMultiple: number;
  buildingFrom: number;
  excellentFrom: number;
  /** REQ-HOME-001 AC-5: the net brokerage a deal is planned at, in rupees. */
  planningNetPerDeal: number;
  /** Null while the team uses the defaults. */
  fromMonth: string | null;
  canChange: boolean;
  upcoming: TargetSettingsChange[];
}

export interface Targets {
  currentMonth: string;
  month: string;
  editable: boolean;
  teams: { id: string; name: string }[];
  teamId: string | null;
  /** Null when the viewer sees only their own pod. */
  team: TeamTarget | null;
  settings: TargetSettings | null;
  pods: PodTarget[];
}
