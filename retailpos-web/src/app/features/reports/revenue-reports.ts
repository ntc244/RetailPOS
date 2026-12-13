import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';

import { AuthService } from '../../core/auth/auth.service';
import {
  RevenueBreakdownReportDto,
  RevenueReportDto,
} from '../../core/reports/revenue-report.models';
import { RevenueReportService } from '../../core/reports/revenue-report.service';

@Component({
  selector: 'app-revenue-reports',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './revenue-reports.html',
})
export class RevenueReports implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly reportService = inject(RevenueReportService);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  readonly fromDate = signal(this.offsetDate(-6));
  readonly toDate = signal(this.offsetDate(0));

  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);

  readonly summary = signal<RevenueReportDto | null>(null);
  readonly breakdown = signal<RevenueBreakdownReportDto | null>(null);

  ngOnInit(): void {
    this.loadReports();
  }

  applyPreset(daysBack: number): void {
    this.fromDate.set(this.offsetDate(-daysBack));
    this.toDate.set(this.offsetDate(0));
    this.loadReports();
  }

  loadReports(): void {
    const store = this.storeCode();
    const from = this.fromDate();
    const to = this.toDate();

    if (!store || !from || !to) {
      this.errorMessage.set('Vui lòng chọn đầy đủ từ ngày và đến ngày.');
      return;
    }

    if (from > to) {
      this.errorMessage.set('Từ ngày không được lớn hơn đến ngày.');
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);

    forkJoin({
      summary: this.reportService.getRevenueReport(store, from, to),
      breakdown: this.reportService.getRevenueBreakdown(store, from, to),
    }).subscribe({
      next: ({ summary, breakdown }) => {
        this.summary.set(summary);
        this.breakdown.set(breakdown);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err));
      },
    });
  }

formatShiftNumber(shiftNumber: string): string {
    // Dạng chuẩn: SH-yyyyMMddHHmmss-<32hex> -> rút gọn thành SH-dd/MM HH:mm
    const match = /^SH-(\d{4})(\d{2})(\d{2})(\d{2})(\d{2})\d{2}-([a-f0-9]+)$/i.exec(shiftNumber);
    if (match) {
      const [, , month, day, hour, minute, suffix] = match;
      return `SH-${day}/${month} ${hour}:${minute} (#${suffix.slice(0, 4)})`;
    }
    return shiftNumber.length > 20
      ? `${shiftNumber.slice(0, 14)}…${shiftNumber.slice(-4)}`
      : shiftNumber;
  }

  paymentMethodLabel(method: string): string {
    switch (method.toUpperCase()) {
      case 'CASH':
        return 'Tiền mặt (CASH)';
      case 'CARD':
        return 'Thẻ ngân hàng (CARD)';
      case 'E_WALLET':
        return 'Ví điện tử (E_WALLET)';
      default:
        return method;
    }
  }

  private offsetDate(days: number): string {
    const d = new Date();
    d.setDate(d.getDate() + days);
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  private extractError(err: HttpErrorResponse): string {
    if (err.status === 403) {
      return 'Bạn không có quyền xem báo cáo doanh thu (yêu cầu vai trò ADMIN hoặc MANAGER).';
    }
    const body = err.error as { message?: string; detail?: string } | null;
    if (body?.message?.includes('between 1 and 31 days')) {
      return 'Khoảng thời gian báo cáo tối đa 31 ngày.';
    }
    return body?.message || body?.detail || 'Không tải được dữ liệu báo cáo doanh thu.';
  }
}