
import { NgClass } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import {
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet
} from '@angular/router';

import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [
    NgClass,
    RouterOutlet,
    RouterLink,
    RouterLinkActive
  ],
  templateUrl: './app-shell.html'
})
export class AppShell {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

readonly storeCode =
    this.auth.activeStoreCode.asReadonly();

  readonly isManagerOrAdmin =
    this.auth.isManagerOrAdmin;

  // Thu gọn sidebar trên máy tính
  readonly collapsed = signal(false);

  // Mở sidebar trên điện thoại
  readonly mobileOpen = signal(false);

  toggleDesktop(): void {
    this.collapsed.update(value => !value);
  }

  toggleMobile(): void {
    this.mobileOpen.update(value => !value);
  }

  closeMobile(): void {
    this.mobileOpen.set(false);
  }

  logout(): void {
    this.auth.logout();
    this.closeMobile();

    void this.router.navigate(['/login']);
  }
}
