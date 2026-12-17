import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { DayOfWeek } from '../../shared/calendar';
import {
  AddMemberRequest,
  MemberAccess,
  MemberDetail,
  MemberWeeklyOffChoice,
  Members,
  RosterLineRequest,
} from './members.models';

/** REQ-SETUP-003. Every change to a member answers with that member's page. */
@Injectable({ providedIn: 'root' })
export class MembersApi {
  private readonly http = inject(HttpClient);

  list(): Observable<Members> {
    return this.http.get<Members>('/api/members');
  }

  get(memberId: string): Observable<MemberDetail> {
    return this.http.get<MemberDetail>(`/api/members/${memberId}`);
  }

  add(member: AddMemberRequest): Observable<MemberDetail> {
    return this.http.post<MemberDetail>('/api/members', member);
  }

  /** Replaces name, email and designation (REQ-SETUP-008: null means none). */
  update(
    memberId: string,
    name: string,
    email: string,
    designationId: string | null,
  ): Observable<MemberDetail> {
    return this.http.put<MemberDetail>(`/api/members/${memberId}`, { name, email, designationId });
  }

  changeFrom(
    memberId: string,
    fromMonth: string,
    line: RosterLineRequest,
  ): Observable<MemberDetail> {
    return this.http.post<MemberDetail>(`/api/members/${memberId}/roster`, { fromMonth, line });
  }

  /** Out of their pod from next month; this month still counts them. */
  removeFromPod(memberId: string): Observable<MemberDetail> {
    return this.http.post<MemberDetail>(`/api/members/${memberId}/remove-from-pod`, null);
  }

  /** Out of the company from next month; this month still counts them. */
  removeFromCompany(memberId: string): Observable<MemberDetail> {
    return this.http.post<MemberDetail>(`/api/members/${memberId}/remove`, null);
  }

  /** REQ-SETUP-005: emails a one-time link; sending again replaces the earlier link. */
  invite(memberId: string): Observable<MemberAccess> {
    return this.http.post<MemberAccess>(`/api/members/${memberId}/invitation`, null);
  }

  cancelInvitation(memberId: string): Observable<MemberAccess> {
    return this.http.delete<MemberAccess>(`/api/members/${memberId}/invitation`);
  }

  /** REQ-SETUP-005 AC-7: inactive members can't sign in. */
  setActive(memberId: string, active: boolean): Observable<MemberAccess> {
    return this.http.put<MemberAccess>(`/api/members/${memberId}/active`, { active });
  }

  changeWeeklyOff(
    memberId: string,
    choice: MemberWeeklyOffChoice,
    day: DayOfWeek | null,
    fromMonth: string,
  ): Observable<MemberDetail> {
    return this.http.put<MemberDetail>(`/api/members/${memberId}/weekly-off`, {
      choice,
      day,
      fromMonth,
    });
  }
}
