
import { DecimalPipe } from '@angular/common';
import {
  HttpClient,
  HttpErrorResponse
} from '@angular/common/http';

import {
  Component,
  OnInit,
  computed,
  inject,
  signal
} from '@angular/core';

import { Router } from '@angular/router';

import { API_BASE_URL } from '../../core/api.config';
import { AuthService } from '../../core/auth/auth.service';

import { RevenueReportService } from
  '../../core/reports/revenue-report.service';

import {
  DailyRevenueDto,
  RevenueReportDto
} from '../../core/reports/revenue-report.models';

interface RegisterDto {
  registerId: number;
  registerCode: string;
  registerName: string;
  isActive: boolean;
  hasOpenShift: boolean;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [DecimalPipe],
  templateUrl: './dashboard.html'
})
export class Dashboard implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly revenueService =
    inject(RevenueReportService);

  readonly storeCode =
    this.auth.activeStoreCode.asReadonly();

  readonly report = signal<RevenueReportDto | null>(null);
  readonly registers = signal<RegisterDto[]>([]);

  readonly revenueLoading = signal(false);
  readonly registersLoading = signal(false);
  readonly registersLoaded = signal(false);

  readonly revenueError = signal('');
  readonly registersError = signal('');

  readonly openRegisterCount = computed(() =>
    this.registers().filter(
      register => register.isActive &&
                  register.hasOpenShift
    ).length
  );

  ngOnInit(): void {
    this.refresh();
  }

  refresh(): void {
    this.loadRevenue();
    this.loadRegisters();
  }

  loadRevenue(): void {
    if (this.revenueLoading()) return;

    this.revenueLoading.set(true);
    this.revenueError.set('');

    this.revenueService.getLastSevenDays(
      this.storeCode()
    ).subscribe({
      next: report => {
        this.report.set(report);
        this.revenueLoading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.revenueLoading.set(false);
        this.report.set(null);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigate(['/login']);
          return;
        }

        if (error.status === 403) {
          this.revenueError.set(
            'Tài khoản không có quyền xem doanh thu.'
          );
          return;
        }

        this.revenueError.set(
          `Không thể tải doanh thu (HTTP ${error.status}).`
        );
      }
    });
  }

  loadRegisters(): void {
    if (this.registersLoading()) return;

    this.registersLoading.set(true);
    this.registersError.set('');

    this.http.get<RegisterDto[]>(
      `${API_BASE_URL}/api/stores/${encodeURIComponent(this.storeCode())}/registers`
    ).subscribe({
      next: data => {
        this.registers.set(data);
        this.registersLoaded.set(true);
        this.registersLoading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.registersLoading.set(false);
        this.registersLoaded.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigate(['/login']);
          return;
        }

        this.registersError.set(
          `Không thể tải quầy thu ngân (HTTP ${error.status}).`
        );
      }
    });
  }

  // Chuyển ngày YYYY-MM-DD thành DD/MM
  formatDay(date: string): string {
    return `${date.slice(8, 10)}/${date.slice(5, 7)}`;
  }

  // Chiều cao cột doanh thu trên biểu đồ
  barPercent(
    revenue: number,
    days: DailyRevenueDto[]
  ): number {
    const maxRevenue = Math.max(
      0,
      ...days.map(day => day.revenue)
    );

    if (maxRevenue <= 0 || revenue <= 0) {
      return 0;
    }

    return Math.max(
      4,
      Math.round(revenue / maxRevenue * 100)
    );
  }
}
