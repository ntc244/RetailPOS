
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';

import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './login.html'
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  username = 'posadmin';
  password = '';
  storeCode = 'TW-001';

  readonly busy = signal(false);
  readonly errorMessage = signal('');

  login(): void {
    if (this.busy()) return;

    const userName = this.username.trim();

    if (!userName || !this.password || !this.storeCode) {
      this.errorMessage.set('Vui lòng nhập đầy đủ thông tin.');
      return;
    }

    this.busy.set(true);
    this.errorMessage.set('');

    this.auth.login({
      userName,
      password: this.password,
      storeCode: this.storeCode
    }).subscribe({
      next: () => {
        this.busy.set(false);
        this.password = '';

        // Trang người dùng muốn vào trước khi đăng nhập
        const returnUrl =
          this.route.snapshot.queryParamMap.get('returnUrl');

        const destination =
          returnUrl?.startsWith('/') &&
          !returnUrl.startsWith('//')
            ? returnUrl
            : '/dashboard';

        void this.router.navigateByUrl(destination);
      },
      error: (error: unknown) => {
        this.busy.set(false);

        if (error instanceof HttpErrorResponse) {
          this.errorMessage.set(
            error.status === 401
              ? 'Tên đăng nhập hoặc mật khẩu không đúng.'
              : `Đăng nhập thất bại (HTTP ${error.status}).`
          );
        } else {
          this.errorMessage.set(
            'Phản hồi đăng nhập không hợp lệ.'
          );
        }
      }
    });
  }
}
