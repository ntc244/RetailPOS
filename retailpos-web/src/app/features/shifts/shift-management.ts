import { HttpClient, HttpErrorResponse } from '@angular/common/http';

import { Component, OnInit, computed, inject, signal } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { API_BASE_URL } from '../../core/api.config';
import { AuthService } from '../../core/auth/auth.service';

import {
  CurrentCashierShiftDto,
  ShiftReconciliationDto,
  ShiftService,
  CloseCashierShiftResponseDto,
} from '../../core/shifts/shift.service';

import { DecimalPipe } from '@angular/common';

interface RegisterDto {
  registerId: number;
  registerCode: string;
  registerName: string;
  isActive: boolean;
  hasOpenShift: boolean;
}

@Component({
  selector: 'app-shift-management',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './shift-management.html',
})
export class ShiftManagement implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly shiftService = inject(ShiftService);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  readonly currencyCode = computed(() => (this.storeCode().startsWith('VN-') ? 'VND' : 'TWD'));

  readonly registers = signal<RegisterDto[]>([]);
  readonly selectedRegisterCode = signal('');

  readonly currentShift = signal<CurrentCashierShiftDto | null>(null);

  // Bao cao doi soat tien mat
  readonly reconciliation = signal<ShiftReconciliationDto | null>(null);

  readonly reconciliationLoading = signal(false);
  readonly reconciliationError = signal('');

  readonly countedCashAmount = signal<number | null>(null);
  readonly closeReviewBusy = signal(false);
  readonly closingBusy = signal(false);
  readonly closeConfirmOpen = signal(false);
  readonly closeError = signal('');

  readonly closedShift = signal<CloseCashierShiftResponseDto | null>(null);

  // Trường hợp API có thể đã đóng ca nhưng phản hồi bị mất
  readonly closeOutcomeUnknown = signal(false);

  readonly cashDifference = computed(() => {
    const report = this.reconciliation();
    const counted = this.countedCashAmount();

    if (
      !report ||
      counted === null ||
      !Number.isFinite(counted) ||
      !Number.isInteger(counted) ||
      counted < 0
    ) {
      return null;
    }

    return Math.round((counted - report.expectedCashAmount) * 100) / 100;
  });

  // Ngan ket qua API cu ghi de du lieu moi
  private reconciliationRequestVersion = 0;

  readonly registersLoading = signal(false);
  readonly shiftLoading = signal(false);
  readonly shiftLoaded = signal(false);
  readonly actionBusy = signal(false);

  readonly errorMessage = signal('');
  readonly successMessage = signal('');

  openingCashAmount: number | null = 0;

  readonly selectedRegister = computed(
    () => this.registers().find((r) => r.registerCode === this.selectedRegisterCode()) ?? null,
  );

  readonly busy = computed(
    () => this.registersLoading() || this.shiftLoading() || this.actionBusy(),
  );

  ngOnInit(): void {
    this.loadRegisters();
  }

  loadRegisters(): void {
    if (this.busy()) return;

    this.registersLoading.set(true);
    this.errorMessage.set('');

    const store = encodeURIComponent(this.storeCode());

    this.http.get<RegisterDto[]>(`${API_BASE_URL}/api/stores/${store}/registers`).subscribe({
      next: (data) => {
        this.registersLoading.set(false);

        const active = data.filter((r) => r.isActive);
        this.registers.set(active);

        const selected =
          active.find((r) => r.registerCode === this.selectedRegisterCode()) ?? active[0];

        this.selectRegister(selected?.registerCode ?? '');
      },

      error: (error: HttpErrorResponse) => {
        this.registersLoading.set(false);
        this.registers.set([]);
        this.currentShift.set(null);
        this.shiftLoaded.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.errorMessage.set(`Không thể tải quầy thu ngân (HTTP ${error.status}).`);
      },
    });
  }

  selectRegister(registerCode: string): void {
    if (this.actionBusy()) return;

    this.selectedRegisterCode.set(registerCode);
    this.currentShift.set(null);
    this.countedCashAmount.set(null);
    this.reconciliationRequestVersion++;
    this.reconciliation.set(null);
    this.reconciliationLoading.set(false);
    this.reconciliationError.set('');

    this.shiftLoaded.set(false);
    this.errorMessage.set('');
    this.successMessage.set('');

    if (!registerCode) {
      this.shiftLoading.set(false);
      this.shiftLoaded.set(true);
      return;
    }

    this.loadCurrentShift();
  }

  loadCurrentShift(): void {
    if (this.actionBusy()) return;

    const registerCode = this.selectedRegisterCode();

    if (!registerCode) return;

    this.shiftLoading.set(true);
    this.shiftLoaded.set(false);
    this.currentShift.set(null);
    this.reconciliationRequestVersion++;
    this.reconciliation.set(null);
    this.reconciliationLoading.set(false);
    this.reconciliationError.set('');
    this.errorMessage.set('');

    this.shiftService.getCurrentShift(this.storeCode(), registerCode).subscribe({
      next: (shift) => {
        // Tránh dùng dữ liệu từ quầy vừa chuyển đi
        if (this.selectedRegisterCode() !== registerCode) {
          return;
        }

        this.currentShift.set(shift);
        this.shiftLoading.set(false);
        this.shiftLoaded.set(true);
        this.loadReconciliation(shift);
      },

      error: (error: HttpErrorResponse) => {
        if (this.selectedRegisterCode() !== registerCode) {
          return;
        }

        this.shiftLoading.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        // API current trả 404 khi không có ca OPEN
        if (error.status === 404) {
          this.currentShift.set(null);
          this.shiftLoaded.set(true);
          return;
        }

        this.shiftLoaded.set(false);
        this.errorMessage.set(`Không thể kiểm tra ca (HTTP ${error.status}).`);
      },
    });
  }

  // Lay bao cao doi soat cua ca hien tai
  loadReconciliation(shift: CurrentCashierShiftDto): void {
    const version = ++this.reconciliationRequestVersion;
    const storeCode = this.storeCode();
    const registerCode = this.selectedRegisterCode();

    this.reconciliationLoading.set(true);
    this.reconciliationError.set('');
    this.reconciliation.set(null);
    this.countedCashAmount.set(null);

    this.shiftService.getReconciliation(storeCode, registerCode, shift.cashierShiftId).subscribe({
      next: (report) => {
        if (
          version !== this.reconciliationRequestVersion ||
          this.selectedRegisterCode() !== registerCode ||
          this.currentShift()?.cashierShiftId !== shift.cashierShiftId
        ) {
          return;
        }

        this.reconciliationLoading.set(false);

        if (
          report.cashierShiftId !== shift.cashierShiftId ||
          report.storeCode.toUpperCase() !== storeCode.toUpperCase() ||
          report.registerCode.toUpperCase() !== registerCode.toUpperCase()
        ) {
          this.reconciliationError.set('Dữ liệu đối soát không khớp cửa hàng hoặc ca.');
          return;
        }

        this.reconciliation.set(report);
      },

      error: (error: HttpErrorResponse) => {
        if (
          version !== this.reconciliationRequestVersion ||
          this.selectedRegisterCode() !== registerCode
        ) {
          return;
        }

        this.reconciliationLoading.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.reconciliationError.set(
          error.status === 403
            ? 'Tài khoản không có quyền xem đối soát.'
            : `Không thể tải đối soát (HTTP ${error.status}).`,
        );
      },
    });
  }

  canOpenShift(): boolean {
    const amount = this.openingCashAmount;

    return (
      !this.busy() &&
      this.shiftLoaded() &&
      this.selectedRegister() !== null &&
      this.currentShift() === null &&
      typeof amount === 'number' &&
      Number.isFinite(amount) &&
      amount >= 0
    );
  }

  openShift(): void {
    if (!this.canOpenShift()) return;

    const amount = this.openingCashAmount;
    const registerCode = this.selectedRegisterCode();

    if (amount === null) return;

    this.actionBusy.set(true);
    this.errorMessage.set('');
    this.successMessage.set('');

    this.shiftService.openShift(this.storeCode(), registerCode, amount).subscribe({
      next: () => {
        this.actionBusy.set(false);
        this.successMessage.set('Đã mở ca thu ngân thành công.');

        // Lấy lại ID ca do Backend tạo
        this.loadCurrentShift();
      },

      error: (error: HttpErrorResponse) => {
        this.actionBusy.set(false);

        this.shiftLoaded.set(false);
        this.currentShift.set(null);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 409) {
          this.errorMessage.set(
            'Không thể mở ca: quầy có thể đã có ' + 'ca đang hoạt động. Hãy kiểm tra lại.',
          );
          return;
        }

        this.errorMessage.set(
          `Mở ca thất bại (HTTP ${error.status}). ` + 'Hãy kiểm tra trạng thái trước khi thử lại.',
        );
      },
    });
  }

  reviewCloseShift(): void {
    const shift = this.currentShift();
    const report = this.reconciliation();
    const counted = this.countedCashAmount();

    if (
      !shift ||
      !report ||
      shift.shiftStatus !== 'OPEN' ||
      counted === null ||
      this.cashDifference() === null ||
      this.busy() ||
      this.reconciliationLoading() ||
      this.closeReviewBusy() ||
      this.closingBusy() ||
      this.closeOutcomeUnknown()
    ) {
      return;
    }

    this.closeReviewBusy.set(true);
    this.closeError.set('');
    this.closeConfirmOpen.set(false);

    // Lấy số liệu mới nhất trước khi xác nhận
    this.shiftService
      .getReconciliation(this.storeCode(), shift.registerCode, shift.cashierShiftId)
      .subscribe({
        next: (latest) => {
          this.closeReviewBusy.set(false);

          if (
            this.currentShift()?.cashierShiftId !== shift.cashierShiftId ||
            latest.cashierShiftId !== shift.cashierShiftId ||
            latest.shiftStatus !== 'OPEN' ||
            latest.registerCode.toUpperCase() !== shift.registerCode.toUpperCase() ||
            latest.storeCode.toUpperCase() !== this.storeCode().toUpperCase()
          ) {
            this.closeError.set('Trạng thái ca không còn phù hợp. Hãy làm mới trang.');
            return;
          }

          if (
            latest.expectedCashAmount !== report.expectedCashAmount ||
            latest.cashSaleCount !== report.cashSaleCount ||
            latest.cashSalesAmount !== report.cashSalesAmount
          ) {
            this.reconciliation.set(latest);
            this.countedCashAmount.set(null);
            this.closeError.set('Doanh thu đã thay đổi. Vui lòng kiểm đếm lại tiền mặt.');
            return;
          }

          this.closeConfirmOpen.set(true);
        },

        error: (error: HttpErrorResponse) => {
          this.closeReviewBusy.set(false);
          this.closeError.set(
            `Không thể kiểm tra số liệu trước khi đóng ca (HTTP ${error.status}).`,
          );
        },
      });
  }

  confirmCloseShift(): void {
    const shift = this.currentShift();
    const counted = this.countedCashAmount();

    if (
      !this.closeConfirmOpen() ||
      this.closingBusy() ||
      this.closeReviewBusy() ||
      this.closeOutcomeUnknown() ||
      !shift ||
      shift.shiftStatus !== 'OPEN' ||
      counted === null ||
      this.cashDifference() === null
    ) {
      return;
    }

    this.closeConfirmOpen.set(false);
    this.closingBusy.set(true);
    this.closeError.set('');

    this.shiftService
      .closeShift(this.storeCode(), shift.registerCode, shift.cashierShiftId, counted)
      .subscribe({
        next: (result) => {
          this.closingBusy.set(false);

          if (
            result.cashierShiftId !== shift.cashierShiftId ||
            result.shiftStatus !== 'CLOSED' ||
            result.countedCashAmount !== counted
          ) {
            this.closeOutcomeUnknown.set(true);
            this.closeError.set('Phản hồi không khớp. Cần kiểm tra trạng thái ca trong Backend.');
            return;
          }

          this.closedShift.set(result);

          this.currentShift.set(null);
          this.shiftLoaded.set(false);
          this.reconciliation.set(null);
          this.countedCashAmount.set(null);

          // Đọc lại trạng thái quầy sau khi đóng ca
          this.loadRegisters();
        },

        error: (error: HttpErrorResponse) => {
          this.closingBusy.set(false);

          // Không tự gửi POST đóng ca lần nữa.
          this.closeOutcomeUnknown.set(true);

          this.closeError.set(
            `Yêu cầu đóng ca trả lỗi HTTP ${error.status}. ` +
              'Chưa xác định chắc chắn kết quả. ' +
              'Hãy kiểm tra CashierShifts trong SQL Server ' +
              'trước khi thực hiện thao tác mới.',
          );
        },
      });
  }
}
