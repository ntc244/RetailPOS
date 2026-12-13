import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { AuthService } from '../../core/auth/auth.service';

import {
  SaleHistoryApi,
  SaleHistorySearchParams,
  SaleSummaryDto,
  SaleDetailDto,
  SalePaymentDetailDto,
} from '../../core/sales/sale-history.api';

@Component({
  selector: 'app-sales-history',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './sales-history.html',
})
export class SalesHistory implements OnInit {
  private readonly api = inject(SaleHistoryApi);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  // Danh sách hóa đơn
  readonly sales = signal<SaleSummaryDto[]>([]);

  // Cua so chi tiet hoa don
  readonly detailOpen = signal(false);
  readonly detailLoading = signal(false);
  readonly detailError = signal('');

  // Chi tiet hoa don tu Backend
  readonly selectedSale = signal<SaleDetailDto | null>(null);

  // Chong response cu ghi de response moi
  private detailRequestVersion = 0;

  // Chi cho in phieu tien mat da xac nhan
  readonly printableCashPayment = computed<SalePaymentDetailDto | null>(() => {
    const sale = this.selectedSale();

    if (!sale || sale.saleStatus !== 'COMPLETED' || sale.payments.length !== 1) {
      return null;
    }

    const payment = sale.payments[0];

    if (
      !payment ||
      payment.paymentMethod !== 'CASH' ||
      payment.paymentStatus !== 'CONFIRMED' ||
      payment.amount !== sale.grandTotal ||
      payment.cashTendered === null ||
      payment.changeGiven === null
    ) {
      return null;
    }

    return payment;
  });

  readonly loading = signal(false);
  readonly errorMessage = signal('');

  // Phân trang
  readonly page = signal(1);
  readonly pageSize = signal(10);
  readonly totalCount = signal(0);

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));

  // Các trường nhập bộ lọc
  saleNumber = '';
  registerCode = '';
  cashierShiftId: number | null = null;
  fromDate = '';
  toDate = '';
  selectedPageSize = 10;

  // Điều kiện đã áp dụng cho lần tìm kiếm hiện tại
  private appliedFilters: Omit<SaleHistorySearchParams, 'page' | 'pageSize'> = {};

  // Ngăn request cũ ghi đè kết quả mới
  private requestVersion = 0;

  ngOnInit(): void {
    this.loadPage(1);
  }

  searchSales(): void {
    this.errorMessage.set('');

    if (this.fromDate && this.toDate && this.fromDate > this.toDate) {
      this.errorMessage.set('Ngày bắt đầu không được lớn hơn ngày kết thúc.');
      return;
    }

    let shiftId: number | undefined;

    if (this.cashierShiftId !== null) {
      const id = this.cashierShiftId;

      if (!Number.isInteger(id) || id < 1 || id > 2147483647) {
        this.errorMessage.set('ID ca thu ngân phải là số nguyên dương hợp lệ.');
        return;
      }

      shiftId = id;
    }

    this.appliedFilters = {
      saleNumber: this.saleNumber.trim() || undefined,
      registerCode: this.registerCode.trim() || undefined,
      cashierShiftId: shiftId,
      fromDate: this.fromDate || undefined,
      toDate: this.toDate || undefined,
    };

    this.pageSize.set(Number(this.selectedPageSize));
    this.loadPage(1);
  }

  clearFilters(): void {
    this.saleNumber = '';
    this.registerCode = '';

    this.cashierShiftId = null;

    this.fromDate = '';
    this.toDate = '';
    this.selectedPageSize = 10;

    this.appliedFilters = {};
    this.pageSize.set(10);

    this.loadPage(1);
  }

  loadPage(targetPage: number): void {
    if (targetPage < 1) return;

    const version = ++this.requestVersion;
    const store = this.storeCode();

    this.loading.set(true);
    this.errorMessage.set('');

    const query: SaleHistorySearchParams = {
      ...this.appliedFilters,
      page: targetPage,
      pageSize: this.pageSize(),
    };

    this.api.search(store, query).subscribe({
      next: (response) => {
        if (version !== this.requestVersion || this.storeCode() !== store) {
          return;
        }

        this.sales.set(response.items);
        this.page.set(response.page);
        this.totalCount.set(response.totalCount);
        this.pageSize.set(response.pageSize);

        this.loading.set(false);
      },

      error: (error: HttpErrorResponse) => {
        if (version !== this.requestVersion) return;

        this.loading.set(false);
        this.sales.set([]);
        this.totalCount.set(0);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 403) {
          this.errorMessage.set(
            'Bạn không có quyền xem lịch sử bán hàng. ' +
              'Chức năng này dành cho ADMIN hoặc MANAGER.',
          );
          return;
        }

        this.errorMessage.set(`Không thể tải lịch sử bán hàng (HTTP ${error.status}).`);
      },
    });
  }

  previousPage(): void {
    if (!this.loading() && this.page() > 1) {
      this.loadPage(this.page() - 1);
    }
  }

  nextPage(): void {
    if (!this.loading() && this.page() < this.totalPages()) {
      this.loadPage(this.page() + 1);
    }
  }

  // Mo chi tiet hoa don
  openSaleDetail(saleId: number): void {
    if (!Number.isInteger(saleId) || saleId < 1) {
      return;
    }

    const version = ++this.detailRequestVersion;
    const storeCode = this.storeCode();

    this.detailOpen.set(true);
    this.detailLoading.set(true);
    this.detailError.set('');
    this.selectedSale.set(null);

    this.api.getDetail(storeCode, saleId).subscribe({
      next: (sale) => {
        if (version !== this.detailRequestVersion || this.storeCode() !== storeCode) {
          return;
        }

        this.detailLoading.set(false);

        if (sale.saleId !== saleId || sale.storeCode.toUpperCase() !== storeCode.toUpperCase()) {
          this.detailError.set('Dữ liệu hóa đơn trả về không khớp yêu cầu.');
          return;
        }

        this.selectedSale.set(sale);
      },

      error: (error: HttpErrorResponse) => {
        if (version !== this.detailRequestVersion) {
          return;
        }

        this.detailLoading.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 403) {
          this.detailError.set('Bạn không có quyền xem chi tiết hóa đơn.');
          return;
        }

        if (error.status === 404) {
          this.detailError.set('Không tìm thấy hóa đơn tại cửa hàng này.');
          return;
        }

        this.detailError.set(`Không thể tải chi tiết hóa đơn (HTTP ${error.status}).`);
      },
    });
  }

  // Dong cua so chi tiet
  closeSaleDetail(): void {
    this.detailRequestVersion++;

    this.detailOpen.set(false);
    this.detailLoading.set(false);
    this.detailError.set('');
    this.selectedSale.set(null);
  }

  // In lai hoa don cu
  printSaleReceipt(): void {
    if (!this.printableCashPayment()) {
      return;
    }

    window.print();
  }

  formatSoldAt(value: string): string {
    const date = new Date(value);

    if (Number.isNaN(date.getTime())) return value;

    const timeZone = this.storeCode().toUpperCase().startsWith('VN-')
      ? 'Asia/Ho_Chi_Minh'
      : 'Asia/Taipei';

    return new Intl.DateTimeFormat('vi-VN', {
      timeZone,
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
      hourCycle: 'h23',
    }).format(date);
  }
}
