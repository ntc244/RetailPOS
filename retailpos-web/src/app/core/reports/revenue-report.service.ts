
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';
import {
  RevenueBreakdownReportDto,
  RevenueReportDto,
} from './revenue-report.models';

@Injectable({
  providedIn: 'root'
})
export class RevenueReportService {
  private readonly http = inject(HttpClient);

  getLastSevenDays(
    storeCode: string
  ): Observable<RevenueReportDto> {

    // Múi giờ cửa hàng
    const timeZone = storeCode.startsWith('VN-')
      ? 'Asia/Ho_Chi_Minh'
      : 'Asia/Taipei';

    // Lấy ngày hiện tại ở múi giờ cửa hàng
    const parts = new Intl.DateTimeFormat('en-US', {
      timeZone,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit'
    }).formatToParts(new Date());

    const year = Number(
      parts.find(p => p.type === 'year')?.value
    );

    const month = Number(
      parts.find(p => p.type === 'month')?.value
    );

    const day = Number(
      parts.find(p => p.type === 'day')?.value
    );

    const toDate = [
      year,
      String(month).padStart(2, '0'),
      String(day).padStart(2, '0')
    ].join('-');

    const fromDate = new Date(
      Date.UTC(year, month - 1, day - 6)
    ).toISOString().slice(0, 10);

    return this.getRevenueReport(storeCode, fromDate, toDate);
  }

  getRevenueReport(
    storeCode: string,
    fromDate: string,
    toDate: string
  ): Observable<RevenueReportDto> {
    return this.http.get<RevenueReportDto>(
      `${API_BASE_URL}/api/stores/${encodeURIComponent(storeCode)}/reports/revenue`,
      {
        params: {
          fromDate,
          toDate,
        },
      }
    );
  }

  getRevenueBreakdown(
    storeCode: string,
    fromDate: string,
    toDate: string
  ): Observable<RevenueBreakdownReportDto> {
    return this.http.get<RevenueBreakdownReportDto>(
      `${API_BASE_URL}/api/stores/${encodeURIComponent(storeCode)}/reports/revenue/breakdown`,
      {
        params: {
          fromDate,
          toDate,
        },
      }
    );
  }
}
