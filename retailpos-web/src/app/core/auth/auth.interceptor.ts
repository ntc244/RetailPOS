import {
  HttpErrorResponse,
  HttpInterceptorFn
} from '@angular/common/http';

import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';

import { API_BASE_URL } from '../api.config';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn =
  (request, next) => {

    // Chỉ xử lý các API thuộc Retail POS
    if (!request.url.startsWith(`${API_BASE_URL}/api/`)) {
      return next(request);
    }

    // Không gắn JWT vào API đăng nhập hoặc đăng xuất (đã tự gắn header)
    if (
      request.url === `${API_BASE_URL}/api/auth/login` ||
      request.url === `${API_BASE_URL}/api/auth/logout`
    ) {
      return next(request);
    }

    const auth = inject(AuthService);
    const token = auth.getValidToken();

    // Không có token thì gửi request như bình thường.
    // Backend sẽ tự trả 401 nếu API yêu cầu xác thực.
    if (!token) {
      return next(request);
    }

    // Tự động gắn Authorization Header
    const authenticatedRequest = request.clone({
      setHeaders: {
        Authorization: `Bearer ${token}`
      }
    });

    return next(authenticatedRequest).pipe(
      catchError(error => {
        if (error instanceof HttpErrorResponse) {
          // JWT không hợp lệ, hết hạn, bị thu hồi hoặc tài khoản bị khóa
          if (error.status === 401) {
            auth.clearSession();
          }

          const fallbackMessage =
            error.status === 401
              ? 'Phiên đăng nhập đã hết hạn hoặc bị thu hồi. Vui lòng đăng nhập lại.'
              : error.status === 403
                ? 'Bạn không có quyền thực hiện thao tác này.'
                : error.status === 429
                  ? 'Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.'
                  : null;

          if (fallbackMessage && (!error.error || typeof error.error !== 'object')) {
            return throwError(() => new HttpErrorResponse({
              error: { message: fallbackMessage },
              headers: error.headers,
              status: error.status,
              statusText: error.statusText,
              url: error.url ?? undefined
            }));
          }
        }

        return throwError(() => error);
      })
    );
  };