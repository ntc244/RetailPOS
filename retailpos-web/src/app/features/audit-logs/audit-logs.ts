import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import {
  AuditLogItemDto,
  AuditLogService,
} from '../../core/audit-logs/audit-log.service';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-audit-logs',
  standalone: true,
  imports: [FormsModule, DatePipe],
  templateUrl: './audit-logs.html',
})
export class AuditLogs implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly auditLogService = inject(AuditLogService);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  // Bộ lọc
  readonly filterActionCode = signal('');
  readonly filterEntityType = signal('');
  readonly filterFromDate = signal('');
  readonly filterToDate = signal('');

  // Phân trang
  readonly page = signal(1);
  readonly pageSize = 20;
  readonly totalCount = signal(0);
  readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / this.pageSize))
  );

  readonly items = signal<AuditLogItemDto[]>([]);
  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);

  // Mở rộng xem chi tiết JSON của 1 dòng log
  readonly expandedLogId = signal<number | null>(null);

  ngOnInit(): void {
    this.loadLogs();
  }

  search(): void {
    this.page.set(1);
    this.loadLogs();
  }

  resetFilters(): void {
    this.filterActionCode.set('');
    this.filterEntityType.set('');
    this.filterFromDate.set('');
    this.filterToDate.set('');
    this.page.set(1);
    this.loadLogs();
  }

  goToPage(targetPage: number): void {
    if (targetPage < 1 || targetPage > this.totalPages() || targetPage === this.page()) {
      return;
    }
    this.page.set(targetPage);
    this.loadLogs();
  }

  toggleDetails(auditLogId: number): void {
    this.expandedLogId.update((current) =>
      current === auditLogId ? null : auditLogId
    );
  }

  formatDetailsJson(raw: string): string {
    try {
      return JSON.stringify(JSON.parse(raw), null, 2);
    } catch {
      return raw || '{}';
    }
  }

  loadLogs(): void {
    const store = this.storeCode();
    if (!store) return;

    const fromDate = this.filterFromDate();
    const toDate = this.filterToDate();

    if (fromDate && toDate && fromDate > toDate) {
      this.errorMessage.set('Từ ngày không được lớn hơn đến ngày.');
      return;
    }

    const fromIso = fromDate ? new Date(`${fromDate}T00:00:00`).toISOString() : undefined;
    const toIso = toDate ? new Date(`${toDate}T23:59:59.999`).toISOString() : undefined;

    this.loading.set(true);
    this.errorMessage.set(null);

    this.auditLogService
      .getStoreAuditLogs(store, {
        actionCode: this.filterActionCode(),
        entityType: this.filterEntityType(),
        from: fromIso,
        to: toIso,
        page: this.page(),
        pageSize: this.pageSize,
      })
      .subscribe({
        next: (res) => {
          this.items.set(res.items);
          this.totalCount.set(res.totalCount);
          this.page.set(res.page);
          this.loading.set(false);
        },
        error: (err: HttpErrorResponse) => {
          this.loading.set(false);
          this.errorMessage.set(this.extractError(err));
        },
      });
  }

  private extractError(err: HttpErrorResponse): string {
    if (err.status === 403) {
      return 'Bạn không có quyền xem nhật ký kiểm toán (yêu cầu vai trò ADMIN hoặc MANAGER).';
    }
    const body = err.error as { message?: string; detail?: string } | null;
    return body?.message || body?.detail || 'Không tải được nhật ký kiểm toán.';
  }
}