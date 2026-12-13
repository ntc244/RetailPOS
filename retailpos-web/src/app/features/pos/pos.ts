import { DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  AfterViewInit,
  Component,
  ElementRef,
  HostListener,
  OnInit,
  ViewChild,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { API_BASE_URL } from '../../core/api.config';
import { AuthService } from '../../core/auth/auth.service';
import { CartItem } from '../../core/cart/cart.models';
import { CreateSaleResponseDto, PendingCashCheckout } from '../../core/checkout/checkout.models';
import { CheckoutService } from '../../core/checkout/checkout.service';
import { StoreProductDto } from '../../core/products/product.models';
import { ProductService } from '../../core/products/product.service';
import { CurrentCashierShiftDto, ShiftService } from '../../core/shifts/shift.service';

interface RegisterDto {
  registerId: number;
  registerCode: string;
  registerName: string;
  isActive: boolean;
  hasOpenShift: boolean;
}

@Component({
  selector: 'app-pos',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './pos.html',
})
export class Pos implements OnInit, AfterViewInit {
  @ViewChild('barcodeField') barcodeField?: ElementRef<HTMLInputElement>;
  @ViewChild('searchField') searchField?: ElementRef<HTMLInputElement>;

  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly productService = inject(ProductService);
  private readonly checkoutService = inject(CheckoutService);
  private readonly shiftService = inject(ShiftService);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  readonly registers = signal<RegisterDto[]>([]);
  readonly loading = signal(false);
  readonly errorMessage = signal('');
  readonly loaded = signal(false);

  readonly selectedRegisterCode = signal('');

  readonly activeRegisters = computed(() =>
    this.registers().filter((register) => register.isActive),
  );

  readonly selectedRegister = computed(
    () =>
      this.activeRegisters().find(
        (register) => register.registerCode === this.selectedRegisterCode(),
      ) ?? null,
  );

  // Danh sách sản phẩm từ Backend
  readonly products = signal<StoreProductDto[]>([]);

  // Trạng thái tải sản phẩm
  readonly productsLoading = signal(false);
  readonly productsLoaded = signal(false);
  readonly productsError = signal('');

  // Tìm kiếm tên và SKU
  readonly searchTerm = signal('');

  // Mã vạch nhập từ bàn phím hoặc máy quét
  barcodeInput = '';
  readonly barcodeLoading = signal(false);
  readonly barcodeMessage = signal('');
  readonly barcodeResult = signal<StoreProductDto | null>(null);

  // Lọc danh sách đã tải
  readonly filteredProducts = computed(() => {
    const keyword = this.searchTerm().trim().toLowerCase();

    if (!keyword) {
      return this.products();
    }

    return this.products().filter(
      (product) =>
        product.productName.toLowerCase().includes(keyword) ||
        product.sku.toLowerCase().includes(keyword) ||
        (product.primaryBarcode ?? '').toLowerCase().includes(keyword),
    );
  });

  // Danh sách sản phẩm trong giỏ
  readonly cart = signal<CartItem[]>([]);

  // Thông báo của giỏ hàng
  readonly cartMessage = signal('');

  // Tổng số lượng sản phẩm
  readonly cartCount = computed(() =>
    this.cart().reduce((total, item) => total + item.quantity, 0),
  );

// Tổng tiền tham khảo
  readonly cartTotal = computed(() =>
    this.cart().reduce(
      (total, item) => total + (item.product.sellingPrice ?? 0) * item.quantity,
      0,
    ),
  );

  // Giảm giá toàn đơn nhập từ giao diện
  readonly discountInput = signal<number | null>(null);

  // Giảm giá hợp lệ (0 <= discount <= cartTotal)
  readonly appliedDiscount = computed(() => {
    const subtotal = this.cartTotal();
    const raw = this.discountInput();
    if (subtotal <= 0 || raw === null || !Number.isFinite(raw) || raw <= 0) {
      return 0;
    }
    return Math.min(subtotal, Math.round(raw * 100) / 100);
  });

  // Tổng tiền sau giảm giá
  readonly finalTotal = computed(() =>
    Math.max(0, Math.round((this.cartTotal() - this.appliedDiscount()) * 100) / 100),
  );

  // Đơn vị tiền tệ
  readonly cartCurrency = computed(
    () =>
      this.cart()[0]?.product.currencyCode ?? (this.storeCode().startsWith('VN-') ? 'VND' : 'TWD'),
  );

  // Trạng thái cửa sổ thanh toán
  readonly cashDialogOpen = signal(false);

  private readonly pendingStorageKey = 'retailpos_pending_cash_checkout_v1';

  // Giao dịch đã gửi nhưng chưa xác nhận hoàn tất
  readonly pendingCheckout = signal<PendingCashCheckout | null>(this.restorePendingCheckout());

  // Trạng thái gọi API
  readonly checkoutBusy = signal(false);
  readonly checkoutError = signal('');

  // Hóa đơn đã được Backend xác nhận
  readonly completedSale = signal<CreateSaleResponseDto | null>(null);

  // Ngăn thao tác khi có giao dịch đang xử lý
  readonly checkoutLocked = computed(() => this.checkoutBusy() || this.pendingCheckout() !== null);

// Tổng tiền cần hiển thị kể cả sau khi tải lại trang
  readonly paymentDisplayTotal = computed(
    () => this.pendingCheckout()?.displayTotal ?? this.finalTotal(),
  );

  readonly paymentDisplayCurrency = computed(
    () => this.pendingCheckout()?.currencyCode ?? this.cartCurrency(),
  );

  // Tiền khách đưa
  readonly cashTendered = signal<number | null>(null);

  // Kiểm tra tiền khách đưa có đủ hay không
  readonly cashEnough = computed(() => {
    const amount = this.cashTendered();

    return (
      this.canCheckout() &&
      amount !== null &&
      Number.isFinite(amount) &&
      amount >= this.finalTotal() &&
      amount >= 0
    );
  });

  // Tiền thối dự kiến
  readonly expectedChange = computed(() => {
    const pending = this.pendingCheckout();

    if (pending) {
      return Math.max(
        0,
        Math.round((pending.request.cashTendered - pending.displayTotal) * 100) / 100,
      );
    }

    if (!this.cashEnough()) return 0;

    return Math.round(((this.cashTendered() ?? 0) - this.finalTotal()) * 100) / 100;
  });

  // Kiểm tra điều kiện cơ bản trước thanh toán
  readonly canCheckout = computed(() => {
    if (
      !this.currentShift() ||
      this.currentShift()?.shiftStatus !== 'OPEN' ||
      this.currentShift()?.registerCode !== this.selectedRegisterCode() ||
      this.shiftLoading() ||
      !this.selectedRegister()?.hasOpenShift ||
      !this.productsLoaded() ||
      this.cart().length === 0
    ) {
      return false;
    }

    return this.cart().every((item) => {
      const current = this.products().find((p) => p.productId === item.product.productId);

      return (
        current !== undefined &&
        current.sellingPrice !== null &&
        Number.isFinite(current.sellingPrice) &&
        Number.isInteger(item.quantity) &&
        item.quantity > 0 &&
        item.quantity <= Math.floor(current.quantityOnHand)
      );
    });
  });

  // Ca thu ngân hiện tại
  readonly currentShift = signal<CurrentCashierShiftDto | null>(null);

  // Trạng thái truy vấn ca
  readonly shiftLoading = signal(false);
  readonly shiftError = signal('');

  ngOnInit(): void {
    const pending = this.pendingCheckout();

    if (pending) {
      // Khôi phục giao dịch chưa rõ kết quả
      this.cashDialogOpen.set(true);
      this.cashTendered.set(pending.request.cashTendered);

      this.checkoutError.set(
        'Phát hiện giao dịch chưa xác nhận. Hãy kiểm tra và thử lại cùng mã yêu cầu.',
      );
    }

    this.loadRegisters();
    this.loadProducts();
  }

  ngAfterViewInit(): void {
    this.focusBarcodeInput();
  }

  focusBarcodeInput(): void {
    setTimeout(() => {
      const el = this.barcodeField?.nativeElement;
      if (el) {
        el.focus();
        el.select();
      }
    });
  }

  focusSearchInput(): void {
    setTimeout(() => {
      const el = this.searchField?.nativeElement;
      if (el) {
        el.focus();
        el.select();
      }
    });
  }

  @HostListener('window:keydown', ['$event'])
  handleKeyboardShortcuts(event: KeyboardEvent): void {
    if (event.key === 'F2') {
      event.preventDefault();
      if (!this.cashDialogOpen() && !this.completedSale()) {
        this.focusBarcodeInput();
      }
      return;
    }

    if (event.key === 'F3') {
      event.preventDefault();
      if (!this.cashDialogOpen() && !this.completedSale()) {
        this.focusSearchInput();
      }
      return;
    }

    if (event.key === 'F9') {
      event.preventDefault();
      if (!this.cashDialogOpen() && !this.completedSale() && this.canCheckout()) {
        this.openCashDialog();
      }
      return;
    }

    if (event.key === 'Escape') {
      if (this.completedSale()) {
        event.preventDefault();
        this.closeCompletedSale();
        this.focusBarcodeInput();
        return;
      }

      if (this.cashDialogOpen() && !this.checkoutLocked()) {
        event.preventDefault();
        this.closeCashDialog();
        this.focusBarcodeInput();
        return;
      }
    }
  }

  loadRegisters(): void {
    if (this.loading()) return;

    if (!this.auth.getValidToken()) {
      void this.router.navigateByUrl('/login');
      return;
    }

    const store = this.storeCode();

    this.loading.set(true);
    this.errorMessage.set('');
    this.loaded.set(false);

    this.http
      .get<RegisterDto[]>(`${API_BASE_URL}/api/stores/${encodeURIComponent(store)}/registers`)
      .subscribe({
        next: (data) => {
          this.registers.set(data);

          const active = data.filter((r) => r.isActive);

          // Giữ quầy đã chọn nếu còn hoạt động
          const preferred =
            active.find((r) => r.registerCode === this.pendingCheckout()?.registerCode) ??
            active.find((r) => r.registerCode === this.selectedRegisterCode()) ??
            active.find((r) => r.hasOpenShift) ??
            active[0];

          this.selectRegister(preferred?.registerCode ?? '');

          this.loading.set(false);
          this.loaded.set(true);
        },

        error: (error: HttpErrorResponse) => {
          this.loading.set(false);
          this.loaded.set(false);

          this.registers.set([]);
          this.selectedRegisterCode.set('');

          if (error.status === 401) {
            this.auth.logout();
            void this.router.navigateByUrl('/login');
            return;
          }

          this.errorMessage.set(`Không thể tải quầy thu ngân (HTTP ${error.status}).`);
        },
      });
  }

  // Tải danh sách sản phẩm
  loadProducts(): void {
    if (this.productsLoading()) return;

    this.productsLoading.set(true);
    this.productsError.set('');
    this.productsLoaded.set(false);

    this.productService.getProducts(this.storeCode()).subscribe({
      next: (data) => {
        this.products.set(data);

        // Cập nhật giá và tồn kho mới nhất cho giỏ
        this.cart.update((items) =>
          items.map((item) => ({
            ...item,
            product: data.find((p) => p.productId === item.product.productId) ?? item.product,
          })),
        );

        this.productsLoading.set(false);
        this.productsLoaded.set(true);
      },

      error: (error: HttpErrorResponse) => {
        this.productsLoading.set(false);
        this.productsLoaded.set(false);
        this.products.set([]);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.productsError.set(`Không thể tải sản phẩm (HTTP ${error.status}).`);
      },
    });
  }

  // Tìm sản phẩm bằng mã vạch
  lookupBarcode(): void {
    const barcode = this.barcodeInput.trim();

    if (!barcode || this.barcodeLoading()) return;

    this.barcodeLoading.set(true);
    this.barcodeMessage.set('');
    this.barcodeResult.set(null);

    this.productService.getByBarcode(this.storeCode(), barcode).subscribe({
      next: (product) => {
        this.barcodeLoading.set(false);
        this.barcodeResult.set(product);
        this.barcodeInput = '';

        if (!this.checkoutLocked() && this.selectedRegister()?.hasOpenShift) {
          this.addToCart(product);
          this.barcodeMessage.set(
            this.cartMessage() || `Đã thêm vào giỏ: ${product.productName}`,
          );
        } else {
          this.barcodeMessage.set(`Đã tìm thấy: ${product.productName}`);
        }

        this.focusBarcodeInput();
      },

      error: (error: HttpErrorResponse) => {
        this.barcodeLoading.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.barcodeMessage.set(
          error.status === 404
            ? 'Không tìm thấy sản phẩm với mã vạch này.'
            : `Lỗi tìm mã vạch (HTTP ${error.status}).`,
        );

        this.focusBarcodeInput();
      },
    });
  }

  // 1. Thêm sản phẩm vào giỏ
  addToCart(product: StoreProductDto): void {
    if (this.checkoutLocked()) return;

    this.cartMessage.set('');

    if (!this.selectedRegister()?.hasOpenShift) {
      this.cartMessage.set('Cần chọn quầy có ca đang mở.');
      return;
    }

    // Lấy thông tin sản phẩm mới nhất đã tải
    const current = this.products().find((p) => p.productId === product.productId);

    if (!current) {
      this.cartMessage.set('Sản phẩm không còn trong danh sách hiện tại.');
      return;
    }

    if (
      current.sellingPrice === null ||
      !Number.isFinite(current.sellingPrice) ||
      current.sellingPrice < 0
    ) {
      this.cartMessage.set('Sản phẩm chưa có giá bán hợp lệ.');
      return;
    }

    const available = Math.max(0, Math.floor(current.quantityOnHand));

    const existing = this.cart().find((item) => item.product.productId === current.productId);

    const nextQuantity = (existing?.quantity ?? 0) + 1;

    if (nextQuantity > available) {
      this.cartMessage.set(`Không đủ tồn kho cho ${current.productName}.`);
      return;
    }

    this.cart.update((items) => {
      if (existing) {
        return items.map((item) =>
          item.product.productId === current.productId
            ? {
                product: current,
                quantity: item.quantity + 1,
              }
            : item,
        );
      }

      return [
        ...items,
        {
          product: current,
          quantity: 1,
        },
      ];
    });
  }

  // 2. Tăng số lượng
  increaseQuantity(productId: number): void {
    if (this.checkoutLocked()) return;

    const item = this.cart().find((x) => x.product.productId === productId);

    if (item) {
      this.addToCart(item.product);
    }
  }

  // 2b. Nhập trực tiếp số lượng
  setItemQuantity(productId: number, rawValue: unknown): void {
    if (this.checkoutLocked()) return;

    this.cartMessage.set('');
    const parsed = typeof rawValue === 'number' ? rawValue : Number(rawValue);

    if (!Number.isFinite(parsed) || !Number.isInteger(parsed)) {
      this.cartMessage.set('Số lượng phải là số nguyên hợp lệ.');
      return;
    }

    if (parsed <= 0) {
      this.removeFromCart(productId);
      return;
    }

    const currentItem = this.cart().find((x) => x.product.productId === productId);
    if (!currentItem) return;

    const latestProduct = this.products().find((p) => p.productId === productId) ?? currentItem.product;
    const available = Math.max(0, Math.floor(latestProduct.quantityOnHand));

    if (parsed > available) {
      this.cartMessage.set(`Không đủ tồn kho cho ${latestProduct.productName} (tối đa ${available}).`);
      return;
    }

    this.cart.update((items) =>
      items.map((item) =>
        item.product.productId === productId
          ? { product: latestProduct, quantity: parsed }
          : item,
      ),
    );
  }

  // 3. Giảm số lượng
  decreaseQuantity(productId: number): void {
    if (this.checkoutLocked()) return;

    this.cart.update((items) =>
      items.flatMap((item) => {
        if (item.product.productId !== productId) {
          return [item];
        }

        if (item.quantity <= 1) {
          return [];
        }

        return [
          {
            ...item,
            quantity: item.quantity - 1,
          },
        ];
      }),
    );

    this.cartMessage.set('');
  }

  // 4. Xóa một sản phẩm
  removeFromCart(productId: number): void {
    if (this.checkoutLocked()) return;

    this.cart.update((items) => items.filter((item) => item.product.productId !== productId));

    this.cartMessage.set('');
  }

  // 5. Xóa toàn bộ giỏ
  clearCart(): void {
    if (this.checkoutLocked()) return;

    this.cart.set([]);
    this.cartMessage.set('');
  }

  // 6. Chuyển quầy
  selectRegister(registerCode: string): void {
    const pending = this.pendingCheckout();

    if (pending && registerCode !== pending.registerCode) {
      this.cartMessage.set('Đang có giao dịch chưa xác nhận tại quầy khác.');
      return;
    }

    const changed = registerCode !== this.selectedRegisterCode();

    if (changed) {
      const hadItems = this.cart().length > 0;

      // Không chuyển giỏ hàng sang quầy khác
      this.cart.set([]);

      this.selectedRegisterCode.set(registerCode);

      this.cartMessage.set(hadItems ? 'Đã làm trống giỏ khi chuyển quầy thu ngân.' : '');
    }

    // Luôn tải lại ca khi chọn hoặc làm mới quầy
    this.loadCurrentShift();
  }

  loadCurrentShift(): void {
    const register = this.selectedRegister();

    // Xóa dữ liệu ca cũ trước khi tải
    this.currentShift.set(null);
    this.shiftError.set('');

    if (!register) {
      this.shiftLoading.set(false);
      return;
    }

    if (!register.hasOpenShift) {
      this.shiftLoading.set(false);
      this.shiftError.set('Quầy chưa có ca thu ngân đang mở.');
      return;
    }

    const registerCode = register.registerCode;
    const storeCode = this.storeCode();

    this.shiftLoading.set(true);

    this.shiftService.getCurrentShift(storeCode, registerCode).subscribe({
      next: (shift) => {
        // Tránh sử dụng dữ liệu quầy cũ
        if (this.selectedRegisterCode() !== registerCode) {
          return;
        }

        this.currentShift.set(shift);
        this.shiftLoading.set(false);
      },

      error: (error: HttpErrorResponse) => {
        if (this.selectedRegisterCode() !== registerCode) {
          return;
        }

        this.shiftLoading.set(false);
        this.currentShift.set(null);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.shiftError.set(
          error.status === 404
            ? 'Không tìm thấy ca OPEN. Hãy tải lại quầy.'
            : `Không thể lấy ca thu ngân (HTTP ${error.status}).`,
        );
      },
    });
  }

  // Mở cửa sổ thanh toán tiền mặt
  openCashDialog(): void {
    if (!this.canCheckout() || this.cartTotal() <= 0) {
      this.cartMessage.set('Giỏ hàng chưa đủ điều kiện thanh toán.');
      return;
    }

    this.cashTendered.set(null);
    this.cashDialogOpen.set(true);
  }

  // Đóng cửa sổ thanh toán
  closeCashDialog(): void {
    if (this.checkoutLocked()) {
      this.checkoutError.set(
        'Giao dịch đã được gửi nhưng chưa xác nhận hoàn tất. ' +
          'Không thể đóng trước khi đối chiếu kết quả.',
      );
      return;
    }

    this.cashDialogOpen.set(false);
    this.cashTendered.set(null);
    this.checkoutError.set('');
  }

  private restorePendingCheckout(): PendingCashCheckout | null {
    try {
      const saved = sessionStorage.getItem(this.pendingStorageKey);

      if (!saved) return null;

      const data = JSON.parse(saved) as Partial<PendingCashCheckout>;

      if (
        typeof data.storeCode !== 'string' ||
        typeof data.registerCode !== 'string' ||
        !Number.isInteger(data.cashierShiftId) ||
        typeof data.request?.checkoutRequestId !== 'string' ||
        !Array.isArray(data.request?.items) ||
        !Number.isFinite(data.request?.cashTendered) ||
        !Number.isFinite(data.displayTotal) ||
        typeof data.currencyCode !== 'string'
      ) {
        return null;
      }

      return data as PendingCashCheckout;
    } catch {
      return null;
    }
  }

  confirmCashCheckout(): void {
    // Không cho tạo thêm request khi đang xử lý
    if (this.checkoutLocked()) return;

    const shift = this.currentShift();
    const amount = this.cashTendered();

    if (
      !this.cashEnough() ||
      !shift ||
      shift.shiftStatus !== 'OPEN' ||
      shift.registerCode !== this.selectedRegisterCode() ||
      amount === null ||
      !Number.isFinite(amount)
    ) {
      this.checkoutError.set('Thông tin thanh toán hoặc ca thu ngân không hợp lệ.');
      return;
    }

    // Đóng băng toàn bộ nội dung giao dịch
    const pending: PendingCashCheckout = {
      storeCode: this.storeCode(),
      registerCode: this.selectedRegisterCode(),
      cashierShiftId: shift.cashierShiftId,

      displayTotal: this.cartTotal(),
      currencyCode: this.cartCurrency(),

      request: {
        checkoutRequestId: crypto.randomUUID(),

        items: this.cart().map((item) => ({
          productId: item.product.productId,
          quantity: item.quantity,
        })),

        cashTendered: amount,
      },
    };

    // Phải lưu thành công trước khi gửi HTTP
    try {
      sessionStorage.setItem(this.pendingStorageKey, JSON.stringify(pending));
    } catch {
      this.checkoutError.set('Không lưu được yêu cầu thanh toán. Chưa gửi giao dịch.');
      return;
    }

    this.pendingCheckout.set(pending);
    this.checkoutError.set('');

    this.sendPendingCheckout();
  }

  private applyConfirmedCheckout(sale: CreateSaleResponseDto, pending: PendingCashCheckout): void {
    const sameRequest =
      sale.checkoutRequestId?.toLowerCase() === pending.request.checkoutRequestId.toLowerCase();

    const sameContext =
      sale.storeCode?.toUpperCase() === pending.storeCode.toUpperCase() &&
      sale.registerCode?.toUpperCase() === pending.registerCode.toUpperCase() &&
      sale.cashierShiftId === pending.cashierShiftId;

    const sameItems =
      Array.isArray(sale.items) &&
      sale.items.length === pending.request.items.length &&
      pending.request.items.every((requestItem) =>
        sale.items.some(
          (saleItem) =>
            saleItem.productId === requestItem.productId &&
            saleItem.quantity === requestItem.quantity,
        ),
      );

    if (
      !sameRequest ||
      !sameContext ||
      !sameItems ||
      sale.paymentMethod !== 'CASH' ||
      sale.saleStatus !== 'COMPLETED' ||
      sale.paymentStatus !== 'CONFIRMED' ||
      sale.cashTendered !== pending.request.cashTendered
    ) {
      this.checkoutError.set(
        'Dữ liệu hóa đơn không khớp yêu cầu gốc. Cần đối chiếu trước khi tiếp tục.',
      );
      return;
    }

    // Hóa đơn đã được Backend xác nhận
    this.completedSale.set(sale);

    sessionStorage.removeItem(this.pendingStorageKey);
    this.pendingCheckout.set(null);

    // Chỉ xóa giỏ khi đã xác nhận thành công
    this.cart.set([]);
    this.cashTendered.set(null);
    this.cashDialogOpen.set(false);
    this.checkoutError.set('');

    // Cập nhật tồn kho và quầy
    this.loadProducts();
    this.loadRegisters();
  }

  sendPendingCheckout(): void {
    const pending = this.pendingCheckout();

    if (!pending || this.checkoutBusy()) return;

    if (pending.storeCode !== this.storeCode()) {
      this.checkoutError.set('Giao dịch thuộc cửa hàng khác. Hãy đăng nhập đúng cửa hàng.');
      return;
    }

    this.checkoutBusy.set(true);
    this.checkoutError.set('');

    this.checkoutService
      .createCashSale(
        pending.storeCode,
        pending.registerCode,
        pending.cashierShiftId,
        pending.request,
      )
      .subscribe({
        next: (sale) => {
          this.checkoutBusy.set(false);
          this.applyConfirmedCheckout(sale, pending);
        },

        error: (error: HttpErrorResponse) => {
          this.checkoutBusy.set(false);

          // Giữ nguyên pendingCheckout trong mọi trường hợp lỗi
          const serverMessage = typeof error.error?.message === 'string' ? error.error.message : '';

          if (error.status === 0 || error.status >= 500) {
            this.checkoutError.set(
              'Chưa xác định được kết quả thanh toán. ' +
                'Không tạo giao dịch mới. Hãy thử lại cùng mã yêu cầu.',
            );
            return;
          }

          if (error.status === 401) {
            this.checkoutError.set(
              'Phiên đăng nhập hết hạn. Giao dịch đã được lưu. ' +
                'Hãy đăng nhập lại để kiểm tra hoặc thử lại.',
            );
            return;
          }

          this.checkoutError.set(
            `API trả HTTP ${error.status}. ` +
              (serverMessage ? `${serverMessage} ` : '') +
              'Yêu cầu đã được giữ lại để đối chiếu hoặc thử lại.',
          );
        },
      });
  }

  // Gửi lại chính xác yêu cầu cũ
  retryPendingCheckout(): void {
    this.sendPendingCheckout();
  }

  checkPendingCheckout(): void {
    const pending = this.pendingCheckout();

    if (!pending || this.checkoutBusy()) return;

    if (pending.storeCode !== this.storeCode()) {
      this.checkoutError.set(
        'Giao dịch thuộc cửa hàng khác. Hãy đăng nhập đúng cửa hàng để kiểm tra.',
      );
      return;
    }

    this.checkoutBusy.set(true);
    this.checkoutError.set('');

    this.checkoutService
      .getByCheckoutRequestId(
        pending.storeCode,
        pending.registerCode,
        pending.cashierShiftId,
        pending.request.checkoutRequestId,
      )
      .subscribe({
        next: (sale) => {
          this.checkoutBusy.set(false);
          this.applyConfirmedCheckout(sale, pending);
        },

        error: (error: HttpErrorResponse) => {
          this.checkoutBusy.set(false);

          if (error.status === 404) {
            this.checkoutError.set(
              'Chưa tìm thấy hóa đơn tương ứng. ' +
                'Yêu cầu gốc vẫn được giữ lại. ' +
                'Bạn có thể thử lại cùng CheckoutRequestId; ' +
                'không tạo đơn mới.',
            );
            return;
          }

          if (error.status === 401) {
            this.checkoutError.set(
              'Phiên đăng nhập hết hạn. Yêu cầu thanh toán vẫn được lưu.',
            );

            void this.router.navigateByUrl('/login');
            return;
          }

          this.checkoutError.set(
            `Không thể tra cứu giao dịch (HTTP ${error.status}). Yêu cầu gốc chưa bị xóa.`,
          );
        },
      });
  }

  // Đóng cửa sổ hóa đơn thành công
  closeCompletedSale(): void {
    this.completedSale.set(null);
  }

  // In phiếu thanh toán đã được Backend xác nhận
  printReceipt(): void {
    const sale = this.completedSale();

    if (
      !sale ||
      sale.saleStatus !== 'COMPLETED' ||
      sale.paymentStatus !== 'CONFIRMED'
    ) {
      return;
    }

    window.print();
  }

  // Định dạng thời gian theo múi giờ cửa hàng
  formatReceiptDate(soldAt: string, storeCode: string): string {
    const date = new Date(soldAt);

    if (Number.isNaN(date.getTime())) {
      return soldAt;
    }

    const timeZone = storeCode.toUpperCase().startsWith('VN-')
      ? 'Asia/Ho_Chi_Minh'
      : 'Asia/Taipei';

    return new Intl.DateTimeFormat('vi-VN', {
      timeZone,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      hourCycle: 'h23',
    }).format(date);
  }
}