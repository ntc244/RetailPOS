
import { inject } from '@angular/core';
import {
  CanActivateFn,
  Router
} from '@angular/router';

import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = (
  _route,
  state
) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  // Có JWT còn hạn thì được truy cập
  if (auth.getValidToken()) {
    return true;
  }

  // Chưa đăng nhập: chuyển về trang Login
  return router.createUrlTree(['/login'], {
    queryParams: {
      returnUrl: state.url
    }
  });
};
