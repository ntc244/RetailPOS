import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { AuthService } from '../../core/auth/auth.service';
import {
  RegisterManagementService,
  StoreRegisterDto,
} from '../../core/registers/register-management.service';

@Component({
  selector: 'app-register-management',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './register-management.html',
})
export class RegisterManagement implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly registerService = inject(RegisterManagementService);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  readonly registers = signal<StoreRegisterDto[]>([]);
  readonly loading = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  // Form tạo quầy mới
  readonly newRegisterCode = signal('');
  readonly newRegisterName = signal('');

  // Form sửa quầy đang chọn
  readonly editingId = signal<number | null>(null);
  readonly editRegisterName = signal('');
  readonly editIsActive = signal(true);

  ngOnInit(): void {
    this.loadRegisters();
  }

  loadRegisters(): void {
    const store = this.storeCode();
    if (!store) return;

    this.loading.set(true);
    this.errorMessage.set(null);

    this.registerService.getRegisters(store).subscribe({
      next: (data) => {
        this.registers.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.errorMessage.set(this.extractError(err, 'Không tải được danh sách quầy.'));
        this.loading.set(false);
      },
    });
  }

  createRegister(): void {
    if (this.submitting()) return;

    const store = this.storeCode();
    const registerCode = this.newRegisterCode().trim().toUpperCase();
    const registerName = this.newRegisterName().trim();

    if (!store || !registerCode || !registerName) {
      this.errorMessage.set('Vui lòng nhập đầy đủ mã quầy và tên quầy.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.registerService
      .createRegister(store, { registerCode, registerName })
      .subscribe({
        next: (created) => {
          this.newRegisterCode.set('');
          this.newRegisterName.set('');
          this.submitting.set(false);
          this.successMessage.set(`Đã tạo quầy ${created.registerCode} (${created.registerName}).`);
          this.loadRegisters();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(this.extractError(err, 'Tạo quầy thất bại.'));
        },
      });
  }

  startEdit(item: StoreRegisterDto): void {
    this.editingId.set(item.registerId);
    this.editRegisterName.set(item.registerName);
    this.editIsActive.set(item.isActive);
    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  cancelEdit(): void {
    this.editingId.set(null);
  }

  saveEdit(item: StoreRegisterDto): void {
    if (this.submitting()) return;

    const store = this.storeCode();
    const registerName = this.editRegisterName().trim();
    const isActive = this.editIsActive();

    if (!store || !registerName) {
      this.errorMessage.set('Tên quầy không được để trống.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.registerService
      .updateRegister(store, item.registerId, { registerName, isActive })
      .subscribe({
        next: (updated) => {
          this.editingId.set(null);
          this.submitting.set(false);
          this.successMessage.set(`Đã cập nhật quầy ${updated.registerCode}.`);
          this.loadRegisters();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(this.extractError(err, 'Cập nhật quầy thất bại.'));
        },
      });
  }

  private extractError(err: HttpErrorResponse, fallback: string): string {
    if (err.status === 403) {
      return 'Bạn không có quyền quản lý quầy (yêu cầu vai trò ADMIN hoặc MANAGER).';
    }
    const body = err.error as { message?: string; detail?: string } | null;
    return body?.message || body?.detail || fallback;
  }
}