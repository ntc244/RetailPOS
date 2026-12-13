import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable,computed, inject, signal } from '@angular/core';
import { tap } from 'rxjs';

import { API_BASE_URL } from '../api.config';

export interface LoginRequest {
  userName: string;
  password: string;
  storeCode: string;
}

export interface LoginResponse {
  accessToken: string;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly http = inject(HttpClient);

  private readonly tokenKey = 'retailpos_access_token';
  private readonly storeKey = 'retailpos_store_code';

  readonly token = signal<string | null>(
    this.loadSavedToken()
  );

readonly activeStoreCode = signal<string>(
    this.token()
      ? sessionStorage.getItem(this.storeKey) ?? ''
      : ''
  );

  readonly roleCodes = computed<string[]>(() => {
    const currentToken = this.token();
    if (!currentToken) {
      return [];
    }

    const payload = this.decodePayload(currentToken);
    const rawRole = payload?.role;

    if (Array.isArray(rawRole)) {
      return rawRole
        .filter((r): r is string => typeof r === 'string')
        .map((r) => r.toUpperCase());
    }

    if (typeof rawRole === 'string' && rawRole.trim()) {
      return [rawRole.trim().toUpperCase()];
    }

    return [];
  });

  readonly isManagerOrAdmin = computed(() =>
    this.roleCodes().some((r) => r === 'ADMIN' || r === 'MANAGER'),
  );

  // Gửi yêu cầu đăng nhập đến Backend
  login(request: LoginRequest) {
    return this.http.post<LoginResponse>(
      `${API_BASE_URL}/api/auth/login`,
      request
    ).pipe(
      tap(response => {
        const token = response.accessToken;

        if (!token || !this.isValidToken(
          token,
          request.storeCode
        )) {
          throw new Error('Invalid login token.');
        }

        sessionStorage.setItem(this.tokenKey, token);
        sessionStorage.setItem(
          this.storeKey,
          request.storeCode
        );

        this.token.set(token);
        this.activeStoreCode.set(request.storeCode);
      })
    );
  }

  // Lấy JWT còn hạn
  getValidToken(): string | null {
    const token = this.token();
    const storeCode = this.activeStoreCode();

    if (!token) {
      return null;
    }

    if (!this.isValidToken(token, storeCode)) {
      this.clearSession();
      return null;
    }

    return token;
  }

  // Đăng xuất: thu hồi token trên server rồi xóa phiên ở trình duyệt
  logout(): void {
    const currentToken = this.token();
    this.clearSession();

    if (currentToken) {
      const headers = new HttpHeaders({
        Authorization: `Bearer ${currentToken}`
      });

      this.http.post(
        `${API_BASE_URL}/api/auth/logout`,
        {},
        { headers }
      ).subscribe({
        error: () => {
          // Bỏ qua lỗi mạng/401 nếu token đã hết hạn sẵn
        }
      });
    }
  }

  // Xóa dữ liệu đăng nhập cục bộ
  clearSession(): void {
    sessionStorage.removeItem(this.tokenKey);
    sessionStorage.removeItem(this.storeKey);

    this.token.set(null);
    this.activeStoreCode.set('');
  }

  // Đọc token đã lưu trước đó
  private loadSavedToken(): string | null {
    const token = sessionStorage.getItem(this.tokenKey);
    const storeCode = sessionStorage.getItem(this.storeKey);

    if (
      token &&
      storeCode &&
      this.isValidToken(token, storeCode)
    ) {
      return token;
    }

    sessionStorage.removeItem(this.tokenKey);
    sessionStorage.removeItem(this.storeKey);
    return null;
  }

  // Kiểm tra hạn sử dụng và mã cửa hàng trong JWT
  private isValidToken(
    token: string,
    storeCode: string
  ): boolean {
    const payload = this.decodePayload(token);
    if (!payload) {
      return false;
    }

    const now = Math.floor(Date.now() / 1000);

    return (
      typeof payload.exp === 'number' &&
      payload.exp > now + 10 &&
      payload.store_code?.toUpperCase() ===
        storeCode.toUpperCase()
    );
  }

  private decodePayload(token: string): {
    exp?: number;
    store_code?: string;
    role?: string | string[];
  } | null {
    try {
      const parts = token.split('.');
      if (parts.length !== 3) {
        return null;
      }

      const base64 = parts[1]
        .replace(/-/g, '+')
        .replace(/_/g, '/');

      const padded = base64.padEnd(
        Math.ceil(base64.length / 4) * 4,
        '='
      );

      return JSON.parse(atob(padded)) as {
        exp?: number;
        store_code?: string;
        role?: string | string[];
      };
    } catch {
      return null;
    }
  }
}