import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';

export interface AuditLogItemDto {
  auditLogId: number;
  storeCode: string;
  actorUserId: number | null;
  actorUserName: string | null;
  actionCode: string;
  entityType: string;
  entityId: string;
  outcome: string;
  detailsJson: string;
  requestId: string;
  occurredAt: string;
}

export interface AuditLogPagedResultDto {
  page: number;
  pageSize: number;
  totalCount: number;
  items: AuditLogItemDto[];
}

export interface AuditLogQueryParams {
  actionCode?: string;
  entityType?: string;
  from?: string;
  to?: string;
  page: number;
  pageSize: number;
}

@Injectable({
  providedIn: 'root',
})
export class AuditLogService {
  private readonly http = inject(HttpClient);

  getStoreAuditLogs(
    storeCode: string,
    query: AuditLogQueryParams
  ): Observable<AuditLogPagedResultDto> {
    const store = encodeURIComponent(storeCode);
    let params = new HttpParams()
      .set('page', query.page)
      .set('pageSize', query.pageSize);

    if (query.actionCode?.trim()) {
      params = params.set('actionCode', query.actionCode.trim());
    }
    if (query.entityType?.trim()) {
      params = params.set('entityType', query.entityType.trim());
    }
    if (query.from) {
      params = params.set('from', query.from);
    }
    if (query.to) {
      params = params.set('to', query.to);
    }

    return this.http.get<AuditLogPagedResultDto>(
      `${API_BASE_URL}/api/stores/${store}/audit-logs`,
      { params }
    );
  }
}