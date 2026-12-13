import { inject } from '@angular/core';
import { CanActivateFn, Router, Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { AuthService } from './core/auth/auth.service';

const managerGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return auth.isManagerOrAdmin() ? true : router.createUrlTree(['/pos']);
};

export const routes: Routes = [
  // Trang đăng nhập, không có Sidebar
  {
    path: 'login',
    title: 'Đăng nhập | Retail POS',
    loadComponent: () => import('./features/auth/login/login').then((m) => m.Login),
  },

  // Khu vực quản lý có Sidebar + Header
  {
    path: '',
    canActivate: [authGuard],
    canActivateChild: [authGuard],
    loadComponent: () => import('./layouts/app-shell/app-shell').then((m) => m.AppShell),

    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'dashboard',
      },
      {
        path: 'dashboard',
        title: 'Dashboard | Retail POS',
        loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard),
      },

      {
        path: 'pos',
        title: 'Bán hàng | Retail POS',
        loadComponent: () => import('./features/pos/pos').then((m) => m.Pos),
      },

      {
        path: 'shifts',
        title: 'Quản lý ca | Retail POS',
        loadComponent: () =>
          import('./features/shifts/shift-management').then((m) => m.ShiftManagement),
      },
      {
        path: 'sales-history',
        canActivate: [managerGuard],
        title: 'Lịch sử bán hàng | Retail POS',
        loadComponent: () =>
          import('./features/sales-history/sales-history').then((m) => m.SalesHistory),
      },
      {
        path: 'products',
        title: 'Sản phẩm và tồn kho | Retail POS',
        loadComponent: () =>
          import('./features/products/product-management').then((m) => m.ProductManagement),
      },
      {
        path: 'registers',
        canActivate: [managerGuard],
        title: 'Quầy thu ngân | Retail POS',
        loadComponent: () =>
          import('./features/registers/register-management').then((m) => m.RegisterManagement),
      },
      {
        path: 'users',
        canActivate: [managerGuard],
        title: 'Nhân sự & phân quyền | Retail POS',
        loadComponent: () =>
          import('./features/users/user-management').then((m) => m.UserManagement),
      },
      {
        path: 'reports',
        canActivate: [managerGuard],
        title: 'Báo cáo doanh thu | Retail POS',
        loadComponent: () =>
          import('./features/reports/revenue-reports').then((m) => m.RevenueReports),
      },
      {
        path: 'audit-logs',
        canActivate: [managerGuard],
        title: 'Nhật ký kiểm toán | Retail POS',
        loadComponent: () =>
          import('./features/audit-logs/audit-logs').then((m) => m.AuditLogs),
      },
    ],
  },

  // Đường dẫn không tồn tại
  {
    path: '**',
    redirectTo: 'dashboard',
  },
];
