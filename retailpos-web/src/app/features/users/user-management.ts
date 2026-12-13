import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { AuthService } from '../../core/auth/auth.service';
import {
  StoreRoleCode,
  StoreUserDto,
  UserManagementService,
} from '../../core/users/user-management.service';

@Component({
  selector: 'app-user-management',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './user-management.html',
})
export class UserManagement implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly userService = inject(UserManagementService);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  readonly roles: { code: StoreRoleCode; label: string }[] = [
    { code: 'ADMIN', label: 'Quản trị viên (ADMIN)' },
    { code: 'MANAGER', label: 'Quản lý cửa hàng (MANAGER)' },
    { code: 'CASHIER', label: 'Thu ngân (CASHIER)' },
  ];

  readonly users = signal<StoreUserDto[]>([]);
  readonly loading = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  // Form tạo nhân sự mới
  readonly newUserName = signal('');
  readonly newDisplayName = signal('');
  readonly newEmail = signal('');
  readonly newPassword = signal('');
  readonly newRoleCode = signal<StoreRoleCode>('CASHIER');

  // Form chỉnh sửa nhân sự
  readonly editingUserId = signal<number | null>(null);
  readonly editDisplayName = signal('');
  readonly editEmail = signal('');
  readonly editRoleCode = signal<StoreRoleCode>('CASHIER');
  readonly editIsActive = signal(true);

  ngOnInit(): void {
    this.loadUsers();
  }

  loadUsers(): void {
    const store = this.storeCode();
    if (!store) return;

    this.loading.set(true);
    this.errorMessage.set(null);

    this.userService.getUsers(store).subscribe({
      next: (data) => {
        this.users.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.errorMessage.set(this.extractError(err, 'Không tải được danh sách nhân sự.'));
        this.loading.set(false);
      },
    });
  }

  createUser(): void {
    if (this.submitting()) return;

    const store = this.storeCode();
    const userName = this.newUserName().trim();
    const displayName = this.newDisplayName().trim();
    const email = this.newEmail().trim() || null;
    const password = this.newPassword();
    const roleCode = this.newRoleCode();

    if (!store || !userName || !displayName || !password) {
      this.errorMessage.set('Vui lòng nhập đầy đủ tên đăng nhập, họ tên và mật khẩu.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.userService
      .createUser(store, { userName, displayName, email, password, roleCode })
      .subscribe({
        next: (created) => {
          this.newUserName.set('');
          this.newDisplayName.set('');
          this.newEmail.set('');
          this.newPassword.set('');
          this.newRoleCode.set('CASHIER');
          this.submitting.set(false);
          this.successMessage.set(`Đã thêm nhân sự "${created.displayName}" (${created.userName}).`);
          this.loadUsers();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(this.extractError(err, 'Tạo tài khoản nhân sự thất bại.'));
        },
      });
  }

  startEdit(user: StoreUserDto): void {
    this.editingUserId.set(user.userId);
    this.editDisplayName.set(user.displayName);
    this.editEmail.set(user.email ?? '');
    this.editRoleCode.set(user.roleCode);
    this.editIsActive.set(user.isActive);
    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  cancelEdit(): void {
    this.editingUserId.set(null);
  }

  saveEdit(user: StoreUserDto): void {
    if (this.submitting()) return;

    const store = this.storeCode();
    const displayName = this.editDisplayName().trim();
    const email = this.editEmail().trim() || null;
    const roleCode = this.editRoleCode();
    const isActive = this.editIsActive();

    if (!store || !displayName) {
      this.errorMessage.set('Tên hiển thị không được để trống.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.userService
      .updateUser(store, user.userId, { displayName, email, roleCode, isActive })
      .subscribe({
        next: (updated) => {
          this.editingUserId.set(null);
          this.submitting.set(false);
          this.successMessage.set(`Đã cập nhật nhân sự "${updated.displayName}".`);
          this.loadUsers();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(this.extractError(err, 'Cập nhật nhân sự thất bại.'));
        },
      });
  }

  roleBadgeClass(roleCode: string): string {
    switch (roleCode) {
      case 'ADMIN':
        return 'bg-purple-50 text-purple-700';
      case 'MANAGER':
        return 'bg-blue-50 text-blue-700';
      default:
        return 'bg-slate-100 text-slate-700';
    }
  }

  private extractError(err: HttpErrorResponse, fallback: string): string {
    if (err.status === 403) {
      return 'Bạn không có quyền quản lý nhân sự (yêu cầu vai trò ADMIN hoặc MANAGER).';
    }
    const body = err.error as { message?: string; detail?: string } | null;
    return body?.message || body?.detail || fallback;
  }
}