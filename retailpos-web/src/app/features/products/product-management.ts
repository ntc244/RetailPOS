import { CommonModule } from '@angular/common';
import { BarcodeDirective,BarcodeLabelSize, validateBarcodeForPrint } from './barcode.directive';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

import { Component, OnInit, computed, inject, signal } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { API_BASE_URL } from '../../core/api.config';
import { AuthService } from '../../core/auth/auth.service';

// Dung dung cau truc JSON Backend dang tra ve
interface ProductInventoryDto {
  productId: number;
  sku: string;
  productName: string;
  categoryId: number | null;
  categoryName: string;
  unitName: string;
  primaryBarcode: string | null;
  primaryBarcodeType: string | null;
  sellingPrice: number;
  currencyCode: string;
  quantityOnHand: number;
  productUpdatedAt: string;
  priceRowVersion: string;
}
interface CategoryLookupDto {
  categoryId: number;
  categoryCode: string;
  categoryName: string;
}

interface CreateProductRequestDto {
  sku: string;
  productName: string;
  categoryId: number | null;
  unitName: string;
  primaryBarcode: string | null;
  barcodeType: string | null;
  sellingPrice: number;
}

interface CreateProductResponseDto {
  productId: number;
  sku: string;
  productName: string;
  categoryId: number | null;
  unitName: string;
  primaryBarcode: string | null;
  storeCode: string;
  currencyCode: string;
  sellingPrice: number;
  isActive: boolean;
  createdAt: string;
}

interface ReceiptStockRequestDto {
  productId: number;
  quantity: number;
  movementRequestId: string;
  reason: string | null;
}

interface PendingInventoryReceipt {
  storeCode: string;
  productId: number;
  productName: string;
  unitName: string;
  quantity: number;
  reason: string | null;
  movementRequestId: string;
  createdAt: string;
}

interface ReceiptStockResponseDto {
  inventoryBalanceId: number;
  stockMovementId: number;
  storeCode: string;
  productId: number;
  previousQuantity: number;
  receivedQuantity: number;
  newQuantity: number;
  movementRequestId: string;
  createdAt: string;
}

interface ReceiptAlreadyProcessedDto {
  alreadyProcessed: boolean;
  stockMovementId: number;
  movementRequestId: string;
  message: string;
}

interface GenerateBarcodeResponseDto {
  productId: number;
  barcode: string;
  barcodeType: string;
}

interface LabelSizeSpec {
  size: BarcodeLabelSize;
  displayName: string;
  widthMm: number;
  heightMm: number;
  paddingYMm: number;
  paddingXMm: number;
  gapMm: number;
  nameFontPx: number;
  priceFontPx: number;
  barcodeMaxHeightMm: number;
}

const LABEL_SIZE_SPECS: Record<BarcodeLabelSize, LabelSizeSpec> = {
  '40x30': {
    size: '40x30',
    displayName: '40 × 30 mm',
    widthMm: 40,
    heightMm: 30,
    paddingYMm: 1.2,
    paddingXMm: 1.5,
    gapMm: 0.6,
    nameFontPx: 8.5,
    priceFontPx: 11.5,
    barcodeMaxHeightMm: 15.5,
  },
  '50x30': {
    size: '50x30',
    displayName: '50 × 30 mm',
    widthMm: 50,
    heightMm: 30,
    paddingYMm: 1.5,
    paddingXMm: 2,
    gapMm: 0.8,
    nameFontPx: 9.5,
    priceFontPx: 13,
    barcodeMaxHeightMm: 16.5,
  },
  '60x40': {
    size: '60x40',
    displayName: '60 × 40 mm',
    widthMm: 60,
    heightMm: 40,
    paddingYMm: 2,
    paddingXMm: 2.5,
    gapMm: 1.2,
    nameFontPx: 11.5,
    priceFontPx: 16,
    barcodeMaxHeightMm: 22,
  },
};

@Component({
  selector: 'app-product-management',
  standalone: true,
  imports: [CommonModule, FormsModule, BarcodeDirective],
  templateUrl: './product-management.html',
})
export class ProductManagement implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly storeCode = this.auth.activeStoreCode.asReadonly();

  readonly products = signal<ProductInventoryDto[]>([]);

  // Cau hinh in tem san pham
  readonly labelProduct = signal<ProductInventoryDto | null>(null);

  labelQuantity = 20;

  readonly labelPaperType = signal<'roll' | 'a4'>('roll');

  readonly labelSize = signal<BarcodeLabelSize>('50x30');

  readonly activeLabelSpec = computed<LabelSizeSpec>(
    () => LABEL_SIZE_SPECS[this.labelSize()] ?? LABEL_SIZE_SPECS['50x30'],
  );

  readonly labelError = signal('');

  readonly labelPreviewOpen = signal(false);

  selectLabelSize(size: string): void {
    const normalized: BarcodeLabelSize =
      size === '40x30' || size === '60x40' ? size : '50x30';
    this.labelSize.set(normalized);
    this.labelPreviewOpen.set(false);
    this.labelError.set('');
  }

  // Kiem tra cau hinh in tem
  get labelQuantityValid(): boolean {
    return (
      Number.isInteger(this.labelQuantity) && this.labelQuantity >= 1 && this.labelQuantity <= 200
    );
  }

  // Tao danh sach so thu tu tem can xem truoc
  get labelPreviewNumbers(): number[] {
    if (!this.labelQuantityValid) {
      return [];
    }

    return Array.from({ length: this.labelQuantity }, (_, index) => index + 1);
  }

  openLabelPreview(): void {
    this.labelError.set('');

    const product = this.labelProduct();
    if (!product) {
      return;
    }

    const barcodeCheck = validateBarcodeForPrint(
      product.primaryBarcode,
      product.primaryBarcodeType,
    );
    if (!barcodeCheck.valid) {
      this.labelError.set(barcodeCheck.error);
      return;
    }

    if (!this.hasValidSellingPrice(product.sellingPrice)) {
      this.labelError.set('Sản phẩm chưa có giá bán hợp lệ (> 0). Không thể xem trước tem.');
      return;
    }

    if (!this.labelQuantityValid) {
      this.labelError.set('Số lượng tem phải là số nguyên từ 1 đến 200.');
      return;
    }

   if (this.labelPaperType() !== 'roll') {
      this.labelError.set('Hiện tại chỉ hỗ trợ xem trước tem cuộn (40×30, 50×30, 60×40 mm).');
      return;
    }

    this.labelPreviewOpen.set(true);
  }

  closeLabelPreview(): void {
    this.labelPreviewOpen.set(false);
  }

  printProductLabels(): void {
    this.labelError.set('');

    const product = this.labelProduct();

    if (!product || !this.labelPreviewOpen()) {
      this.labelError.set('Vui lòng xem trước tem trước khi in.');
      return;
    }

    const barcodeCheck = validateBarcodeForPrint(
      product.primaryBarcode,
      product.primaryBarcodeType,
    );
    if (!barcodeCheck.valid) {
      this.labelError.set(barcodeCheck.error);
      return;
    }

    if (!this.hasValidSellingPrice(product.sellingPrice)) {
      this.labelError.set('Sản phẩm phải có giá bán hợp lệ (> 0).');
      return;
    }

    const spec = this.activeLabelSpec();

    if (!this.labelQuantityValid || this.labelPaperType() !== 'roll') {
      this.labelError.set('Chỉ hỗ trợ in từ 1 đến 200 tem cuộn (40×30, 50×30, 60×40 mm).');
      return;
    }

    // Lay cac tem da render tu Angular va JsBarcode.
    const labels = Array.from(document.querySelectorAll<HTMLElement>('.pos-print-label'));

    if (labels.length !== this.labelQuantity) {
      this.labelError.set(
        'Số lượng tem xem trước chưa khớp. ' + 'Hãy đóng và mở lại bản xem trước.',
      );
      return;
    }

    // Kiem tra SVG barcode truoc khi in.
    if (labels.some((label) => !label.querySelector('svg rect'))) {
      this.labelError.set('Mã vạch chưa được tạo hợp lệ. Không thể in.');
      return;
    }

    // Tinh vung rong kha dung theo kich thuoc tem dang chon
    const availableWidthMm = spec.widthMm - spec.paddingXMm * 2;

    // CSS su dung 96px/inch.
    const pxPerMm = 96 / 25.4;
    const maxBarcodeWidthPx = availableWidthMm * pxPerMm;

    for (const label of labels) {
      const svg = label.querySelector<SVGSVGElement>('svg[appBarcode], svg');

      if (!svg) {
        this.labelError.set('Không tìm thấy SVG mã vạch.');
        return;
      }

      const widthAttribute = svg.getAttribute('width');

      let barcodeWidthPx = widthAttribute ? Number.parseFloat(widthAttribute) : Number.NaN;

      // Du phong SVG chi co viewBox.
      if (!Number.isFinite(barcodeWidthPx)) {
        barcodeWidthPx = svg.viewBox.baseVal.width;
      }

      if (!Number.isFinite(barcodeWidthPx) || barcodeWidthPx <= 0) {
        this.labelError.set('Không xác định được chiều rộng mã vạch.');
        return;
      }

      if (barcodeWidthPx > maxBarcodeWidthPx) {
        this.labelError.set(
          `Mã vạch quá rộng cho tem ${spec.displayName}. ` +
            `Chiều rộng mã: ${(barcodeWidthPx / pxPerMm).toFixed(1)} mm. ` +
            `Vùng in cho phép: ${availableWidthMm.toFixed(1)} mm. ` +
            'Vui lòng chọn kích thước tem lớn hơn.',
        );
        return;
      }
    }

    const printWindow = window.open('', '_blank');

    if (!printWindow) {
      this.labelError.set(
        'Trình duyệt đang chặn cửa sổ in. ' + 'Vui lòng cho phép popup và thử lại.',
      );
      return;
    }

    const labelsHtml = labels.map((label) => label.outerHTML).join('\n');

    const printHtml = `
<!DOCTYPE html>
<html lang="vi">
<head>
  <meta charset="UTF-8">
  <title>In tem sản phẩm</title>

  <style>
    @page {
      size: ${spec.widthMm}mm ${spec.heightMm}mm;
      margin: 0;
    }

    * {
      box-sizing: border-box;
      -webkit-print-color-adjust: exact;
      print-color-adjust: exact;
    }

    html, body {
      margin: 0;
      padding: 0;
      background: #ffffff;
      color: #000000;
      font-family: Arial, Helvetica, sans-serif;
    }

    .pos-print-label {
      width: ${spec.widthMm}mm !important;
      height: ${spec.heightMm}mm !important;
      padding: ${spec.paddingYMm}mm ${spec.paddingXMm}mm !important;
      margin: 0 !important;
      border: none !important;
      background: #ffffff !important;
      color: #000000 !important;
      display: flex !important;
      flex-direction: column !important;
      align-items: center !important;
      justify-content: space-between !important;
      gap: ${spec.gapMm}mm !important;
      overflow: hidden !important;
      break-inside: avoid;
      break-after: page;
      page-break-after: always;
    }

    .pos-print-label:last-child {
      break-after: auto;
      page-break-after: auto;
    }

    .pos-label-name {
      width: 100%;
      overflow: hidden;
      white-space: nowrap;
      text-overflow: ellipsis;
      text-align: center;
      font-size: ${spec.nameFontPx}px !important;
      font-weight: 700 !important;
      line-height: 1.2 !important;
    }

    .pos-label-barcode {
      display: flex !important;
      width: 100%;
      flex: 1 1 auto;
      min-height: 0;
      align-items: center;
      justify-content: center;
      overflow: hidden;
      background: #ffffff;
    }

    .pos-label-barcode svg {
      display: block !important;
      width: auto !important;
      height: auto !important;
      max-width: 100% !important;
      max-height: ${spec.barcodeMaxHeightMm}mm !important;
      flex-shrink: 0;
      shape-rendering: crispEdges;
    }

    .pos-label-price {
      width: 100%;
      text-align: center;
      font-size: ${spec.priceFontPx}px !important;
      font-weight: 700 !important;
      line-height: 1.05 !important;
      letter-spacing: 0.2px;
    }
  </style>
</head>

<body>
  ${labelsHtml}
</body>
</html>
`;

    printWindow.document.open();
    printWindow.document.write(printHtml);
    printWindow.document.close();

    printWindow.addEventListener('load', () => {
      printWindow.focus();
      printWindow.print();
    });
  }
private hasValidSellingPrice(price: number | null | undefined): boolean {
    return price !== null && price !== undefined && Number.isFinite(price) && price > 0;
  }

  openLabelForm(product: ProductInventoryDto): void {
    this.labelPreviewOpen.set(false);
    this.labelError.set('');

    if (!product.primaryBarcode?.trim()) {
      this.labelError.set('Sản phẩm chưa có mã vạch. Không thể in tem.');
      return;
    }

    if (!this.hasValidSellingPrice(product.sellingPrice)) {
      this.labelError.set('Sản phẩm chưa có giá bán hợp lệ (> 0). Không thể in tem.');
      return;
    }

    this.labelProduct.set(product);
    this.labelQuantity = 20;
    this.labelPaperType.set('roll');
    this.labelSize.set('50x30');

    const barcodeCheck = validateBarcodeForPrint(
      product.primaryBarcode,
      product.primaryBarcodeType,
    );
    if (!barcodeCheck.valid) {
      this.labelError.set(barcodeCheck.error);
    }
  }

  closeLabelForm(): void {
    this.labelPreviewOpen.set(false);
    this.labelProduct.set(null);
    this.labelError.set('');
  }

  // Trang thai cap ma vach noi bo
  readonly barcodeGeneratingProductId = signal<number | null>(null);
  readonly barcodeError = signal('');
  readonly barcodeSuccess = signal('');

  generateBarcode(product: ProductInventoryDto): void {
    if (this.barcodeGeneratingProductId() !== null) {
      return;
    }

    this.barcodeError.set('');
    this.barcodeSuccess.set('');

    if (product.primaryBarcode?.trim()) {
      this.barcodeError.set('Sản phẩm đã có mã vạch. Không thể tạo thêm.');
      return;
    }

    const store = this.storeCode();
    if (!store) {
      this.barcodeError.set('Không xác định được cửa hàng hiện tại.');
      return;
    }

    const confirmed = window.confirm(
      `Tạo mã vạch nội bộ (CODE128) cho sản phẩm "${product.productName}" (${product.sku})?`,
    );
    if (!confirmed) {
      return;
    }

    const url =
      `${API_BASE_URL}/api/stores/` +
      `${encodeURIComponent(store)}/products/${product.productId}/barcode/generate`;

    this.barcodeGeneratingProductId.set(product.productId);

    this.http.post<GenerateBarcodeResponseDto>(url, {}).subscribe({
      next: (response) => {
        this.barcodeGeneratingProductId.set(null);

        if (!response || response.productId !== product.productId || !response.barcode?.trim()) {
          this.barcodeError.set('Phản hồi tạo mã vạch không hợp lệ.');
          return;
        }

        // Dong bo ngay primaryBarcode va primaryBarcodeType tren danh sach hien tai
        this.products.update((items) =>
          items.map((item) =>
            item.productId === product.productId
              ? {
                  ...item,
                  primaryBarcode: response.barcode,
                  primaryBarcodeType: response.barcodeType,
                }
              : item,
          ),
        );

        this.barcodeSuccess.set(
          `Đã cấp mã vạch nội bộ ${response.barcode} (${response.barcodeType}) cho "${product.productName}".`,
        );

        // Tai lai danh sach tu Backend de dong bo day du
        this.loadProducts();
      },

      error: (error: HttpErrorResponse) => {
        this.barcodeGeneratingProductId.set(null);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 403) {
          this.barcodeError.set(
            'Bạn không có quyền tạo mã vạch. Cần tài khoản ADMIN hoặc MANAGER.',
          );
          return;
        }

        if (error.status === 404) {
          this.barcodeError.set('Không tìm thấy cửa hàng hoặc sản phẩm.');
          return;
        }

        if (error.status === 409) {
          this.barcodeError.set(
            'Sản phẩm đã có mã vạch hoặc xảy ra xung đột. Hãy tải lại danh sách.',
          );
          this.loadProducts();
          return;
        }

        this.barcodeError.set(
          `Không thể tạo mã vạch nội bộ (HTTP ${error.status}). Vui lòng thử lại.`,
        );
      },
    });
  }

  // Trang thai chon san pham de nhap hang
  readonly receiptProduct = signal<ProductInventoryDto | null>(null);

  openReceiptForm(product: ProductInventoryDto): void {
    if (this.pendingReceipt() || this.receiptOutcomeUnknown()) {
      this.receiptError.set(
        'Có giao dịch nhập hàng chưa xác định kết quả. ' +
          'Cần đối chiếu giao dịch cũ trước khi nhập hàng mới.',
      );
      return;
    }
    this.receiptProduct.set(product);
    this.receiptQuantity = null;
    this.receiptReason = '';
    this.receiptError.set('');
    this.receiptValidated.set(false);
    this.receiptRequestId = null;
    this.receiptBusy.set(false);
    this.receiptSuccess.set('');
    this.receiptOutcomeUnknown.set(false);
  }

  closeReceiptForm(): void {
    if (this.receiptBusy() || this.receiptOutcomeUnknown()) {
      return;
    }
    this.receiptProduct.set(null);
    this.receiptQuantity = null;
    this.receiptReason = '';
    this.receiptError.set('');
    this.receiptValidated.set(false);
    this.receiptRequestId = null;
  }
  // Du lieu form nhap hang
  receiptQuantity: number | null = null;
  receiptReason = '';

  readonly receiptError = signal('');
  readonly receiptValidated = signal(false);

  // Trang thai gui API nhap kho
  readonly receiptBusy = signal(false);
  readonly receiptSuccess = signal('');
  readonly receiptOutcomeUnknown = signal(false);

  // Giu nguyen ma giao dich trong mot lan nhap
  private receiptRequestId: string | null = null;

  // Key luu giao dich nhap kho dang cho
  private readonly receiptStorageKey = 'retailpos-pending-inventory-receipt';

  // Giao dich chua xac dinh ket qua
  readonly pendingReceipt = signal<PendingInventoryReceipt | null>(null);

  // Kiem tra du lieu truoc khi gui API
  validateReceiptForm(): void {
    this.receiptError.set('');
    this.receiptValidated.set(false);

    const quantity = this.receiptQuantity;
    const reason = this.receiptReason.trim();

    if (
      quantity === null ||
      !Number.isFinite(quantity) ||
      quantity <= 0 ||
      quantity > 99999999999999.9999 ||
      !/^\d+(\.\d{1,4})?$/.test(String(quantity))
    ) {
      this.receiptError.set('Số lượng phải lớn hơn 0 và có tối đa 4 chữ số thập phân.');
      return;
    }

    if (reason.length > 500) {
      this.receiptError.set('Lý do nhập hàng không được vượt quá 500 ký tự.');
      return;
    }

    this.receiptValidated.set(true);
  }

  private savePendingReceipt(receipt: PendingInventoryReceipt): boolean {
    try {
      localStorage.setItem(this.receiptStorageKey, JSON.stringify(receipt));

      this.pendingReceipt.set(receipt);

      return true;
    } catch {
      this.receiptError.set(
        'Không thể lưu thông tin giao dịch an toàn. ' + 'Vui lòng kiểm tra bộ nhớ trình duyệt.',
      );

      return false;
    }
  }

  private loadPendingReceipt(): void {
    try {
      const saved = localStorage.getItem(this.receiptStorageKey);

      if (!saved) {
        this.pendingReceipt.set(null);
        return;
      }

      const data: unknown = JSON.parse(saved);

      if (!data || typeof data !== 'object' || Array.isArray(data)) {
        throw new Error('Invalid pending receipt');
      }

      const receipt = data as Record<string, unknown>;

      const valid =
        typeof receipt['storeCode'] === 'string' &&
        receipt['storeCode'].trim().length > 0 &&
        typeof receipt['productId'] === 'number' &&
        Number.isSafeInteger(receipt['productId']) &&
        receipt['productId'] > 0 &&
        typeof receipt['quantity'] === 'number' &&
        Number.isFinite(receipt['quantity']) &&
        receipt['quantity'] > 0 &&
        /^\d+(\.\d{1,4})?$/.test(String(receipt['quantity'])) &&
        typeof receipt['movementRequestId'] === 'string' &&
        /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i.test(
          receipt['movementRequestId'],
        ) &&
        typeof receipt['productName'] === 'string' &&
        typeof receipt['unitName'] === 'string' &&
        (receipt['reason'] === null ||
          (typeof receipt['reason'] === 'string' && receipt['reason'].length <= 500)) &&
        typeof receipt['createdAt'] === 'string' &&
        !Number.isNaN(Date.parse(receipt['createdAt']));

      if (!valid) {
        throw new Error('Invalid receipt fields');
      }

      this.pendingReceipt.set(receipt as unknown as PendingInventoryReceipt);

      this.receiptOutcomeUnknown.set(true);
    } catch {
      // Khong xoa ban luu khi du lieu khong hop le.
      this.pendingReceipt.set(null);
      this.receiptOutcomeUnknown.set(true);

      this.receiptError.set(
        'Dữ liệu giao dịch đã lưu không hợp lệ. ' +
          'Không thể tự động khôi phục. ' +
          'Cần đối chiếu lịch sử nhập kho trước khi tiếp tục.',
      );
    }
  }

  private clearPendingReceipt(): void {
    try {
      localStorage.removeItem(this.receiptStorageKey);

      this.pendingReceipt.set(null);
    } catch {
      this.receiptError.set('Không thể xóa dữ liệu giao dịch đã lưu.');
    }
  }

  retryPendingReceipt(): void {
    if (this.receiptBusy()) return;

    const pending = this.pendingReceipt();
    if (!pending) return;

    // Khong gui giao dich cua cua hang khac.
    if (pending.storeCode !== this.storeCode()) {
      this.receiptError.set(
        'Giao dịch thuộc cửa hàng khác. ' + 'Hãy chuyển về đúng cửa hàng trước khi khôi phục.',
      );
      return;
    }

    // Kiem tra du lieu da luu.
    if (
      !Number.isInteger(pending.productId) ||
      pending.productId <= 0 ||
      !Number.isFinite(pending.quantity) ||
      pending.quantity <= 0 ||
      !pending.movementRequestId ||
      pending.movementRequestId.length > 100
    ) {
      this.receiptError.set(
        'Dữ liệu giao dịch đang chờ không hợp lệ. ' + 'Cần kiểm tra lịch sử trong Backend.',
      );
      return;
    }

    const requestId = pending.movementRequestId;

    const request: ReceiptStockRequestDto = {
      productId: pending.productId,
      quantity: pending.quantity,
      movementRequestId: requestId,
      reason: pending.reason,
    };

    const url =
      `${API_BASE_URL}/api/stores/` + `${encodeURIComponent(pending.storeCode)}/inventory/receipts`;

    this.receiptBusy.set(true);
    this.receiptError.set('');
    this.receiptSuccess.set('');

    this.http.post<ReceiptStockResponseDto | ReceiptAlreadyProcessedDto>(url, request).subscribe({
      next: (response) => {
        this.receiptBusy.set(false);

        if (!response || response.movementRequestId !== requestId) {
          this.receiptOutcomeUnknown.set(true);
          this.receiptError.set(
            'Phản hồi không khớp mã giao dịch. ' + 'Không xóa dữ liệu đang chờ.',
          );
          return;
        }

        if ('alreadyProcessed' in response) {
          if (
            response.alreadyProcessed !== true ||
            !Number.isInteger(response.stockMovementId) ||
            response.stockMovementId <= 0
          ) {
            this.receiptError.set('Phản hồi AlreadyProcessed không hợp lệ.');
            return;
          }

          this.receiptSuccess.set(
            `Giao dịch đã được xử lý trước đó. ` + `StockMovement #${response.stockMovementId}.`,
          );
        } else {
          if (
            response.productId !== pending.productId ||
            response.storeCode !== pending.storeCode ||
            response.receivedQuantity !== pending.quantity
          ) {
            this.receiptError.set('Dữ liệu phản hồi không khớp yêu cầu cũ.');
            return;
          }

          this.receiptSuccess.set(
            `Đã khôi phục giao dịch nhập ` +
              `${response.receivedQuantity} ${pending.unitName}. ` +
              `Tồn kho: ${response.previousQuantity} → ` +
              `${response.newQuantity}.`,
          );
        }

        // Chi xoa giao dich sau khi Backend xac nhan.
        this.clearPendingReceipt();

        if (this.pendingReceipt()) {
          this.receiptOutcomeUnknown.set(true);
          this.receiptError.set(
            'Đã xác nhận giao dịch nhưng không thể xóa ' + 'bản lưu trên trình duyệt.',
          );
          return;
        }

        this.receiptOutcomeUnknown.set(false);
        this.receiptRequestId = null;
        this.receiptProduct.set(null);
        this.receiptQuantity = null;
        this.receiptReason = '';
        this.receiptValidated.set(false);

        this.loadProducts();
      },

      error: (error: HttpErrorResponse) => {
        this.receiptBusy.set(false);
        this.receiptOutcomeUnknown.set(true);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 403) {
          this.receiptError.set('Tài khoản hiện tại không có quyền khôi phục ' + 'giao dịch này.');
          return;
        }

        if (error.status === 409) {
          this.receiptError.set(
            'Giao dịch xung đột hoặc thuộc yêu cầu khác. ' + 'Cần kiểm tra lịch sử nhập kho.',
          );
          return;
        }

        this.receiptError.set(
          `Chưa khôi phục được giao dịch (HTTP ${error.status}). ` +
            'Thông tin giao dịch cũ vẫn được giữ nguyên.',
        );
      },
    });
  }

  submitReceipt(): void {
    if (this.receiptBusy() || this.receiptOutcomeUnknown()) {
      return;
    }

    const product = this.receiptProduct();
    if (!product) return;

    // Kiem tra lai du lieu truoc khi gui
    this.validateReceiptForm();

    if (!this.receiptValidated()) return;

    const quantity = this.receiptQuantity;
    if (quantity === null) return;

    const store = this.storeCode();

    if (!store) {
      this.receiptError.set('Không xác định được cửa hàng.');
      return;
    }

    // Tao ID mot lan cho giao dich nay.
    // Khong tao lai ID trong luc request dang xu ly.
    if (!this.receiptRequestId) {
      this.receiptRequestId = crypto.randomUUID();
    }

    const requestId = this.receiptRequestId;

    const request: ReceiptStockRequestDto = {
      productId: product.productId,
      quantity,
      movementRequestId: requestId,
      reason: this.receiptReason.trim() || null,
    };

    const pending: PendingInventoryReceipt = {
      storeCode: store,
      productId: product.productId,
      productName: product.productName,
      unitName: product.unitName,
      quantity,
      reason: request.reason,
      movementRequestId: requestId,
      createdAt: new Date().toISOString(),
    };

    // Khong cho ghi de giao dich cu chua xac nhan
    if (this.pendingReceipt()) {
      this.receiptError.set('Vẫn còn giao dịch đang chờ. Không thể tạo giao dịch mới.');
      return;
    }

    // Bat buoc luu thanh cong truoc khi gui POST
    if (!this.savePendingReceipt(pending)) {
      return;
    }

    const url = `${API_BASE_URL}/api/stores/` + `${encodeURIComponent(store)}/inventory/receipts`;

    this.receiptBusy.set(true);
    this.receiptError.set('');
    this.receiptSuccess.set('');

    this.http.post<ReceiptStockResponseDto | ReceiptAlreadyProcessedDto>(url, request).subscribe({
      next: (response) => {
        this.receiptBusy.set(false);

        if ('alreadyProcessed' in response) {
          if (!response.alreadyProcessed || response.movementRequestId !== requestId) {
            this.receiptOutcomeUnknown.set(true);
            this.receiptError.set('Phản hồi giao dịch không khớp. Hãy kiểm tra Backend.');
            return;
          }

          this.receiptSuccess.set(
            `Giao dịch đã được xử lý trước đó. ` + `Mã lịch sử #${response.stockMovementId}.`,
          );
        } else {
          if (
            response.movementRequestId !== requestId ||
            response.productId !== product.productId ||
            response.storeCode !== store ||
            response.receivedQuantity !== quantity
          ) {
            this.receiptOutcomeUnknown.set(true);
            this.receiptError.set(
              'Phản hồi nhập kho không khớp yêu cầu. ' + 'Cần kiểm tra lịch sử giao dịch.',
            );
            return;
          }

          this.receiptSuccess.set(
            `Đã nhập ${response.receivedQuantity} ` +
              `${product.unitName} thành công. ` +
              `Tồn kho: ${response.previousQuantity} → ` +
              `${response.newQuantity}.`,
          );
        }

        // Backend da xac nhan giao dich thanh cong
        this.clearPendingReceipt();

        // Hoan thanh mot giao dich
        this.receiptProduct.set(null);
        this.receiptRequestId = null;
        this.receiptQuantity = null;
        this.receiptReason = '';
        this.receiptValidated.set(false);

        // Tai lai ton kho moi
        this.loadProducts();
      },

      error: (error: HttpErrorResponse) => {
        this.receiptBusy.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 403) {
          this.receiptError.set('Bạn không có quyền nhập hàng. ' + 'Cần quyền ADMIN hoặc MANAGER.');
          return;
        }

        if (error.status === 400) {
          this.receiptError.set('Số lượng hoặc thông tin nhập kho không hợp lệ.');
          return;
        }

        if (error.status === 404) {
          this.receiptError.set('Không tìm thấy cửa hàng hoặc sản phẩm hợp lệ.');
          return;
        }

        if (error.status === 409) {
          this.receiptOutcomeUnknown.set(true);
          this.receiptError.set(
            'Giao dịch có xung đột. ' + 'Hãy kiểm tra lịch sử nhập kho trước khi thử lại.',
          );
          return;
        }

        // Loi mang, timeout hoac loi server:
        // Khong the ket luan transaction da commit hay chua.
        this.receiptOutcomeUnknown.set(true);

        this.receiptError.set(
          'Chưa xác định được kết quả nhập kho ' +
            `(HTTP ${error.status}). ` +
            'Không gửi một giao dịch mới. ' +
            'Hãy kiểm tra dữ liệu trên Backend.',
        );
      },
    });
  }

  readonly categoryOptions = signal<CategoryLookupDto[]>([]);
  readonly categoriesLoading = signal(false);
  readonly categoriesLoaded = signal(false);
  readonly categoriesError = signal('');

  readonly loading = signal(false);
  readonly errorMessage = signal('');
  // Trang thai bieu mau them san pham
  readonly createFormOpen = signal(false);
  readonly createBusy = signal(false);
  readonly createError = signal('');
  readonly createSuccess = signal('');

  // Khong gui lai POST neu chua ro ket qua
  readonly createOutcomeUnknown = signal(false);

  readonly priceEditingProduct = signal<ProductInventoryDto | null>(null);

  readonly priceBusy = signal(false);
  readonly priceError = signal('');
  readonly priceSuccess = signal('');
  readonly priceOutcomeUnknown = signal(false);
  readonly editProduct = signal<ProductInventoryDto | null>(null);
  readonly editBusy = signal(false);
  readonly editError = signal('');
  readonly editSuccess = signal('');
  readonly editOutcomeUnknown = signal(false);
  readonly editStoreCode = signal('');

  editProductName = '';
  editCategoryId: number | null = null;
  editUnitName = '';

  readonly priceEditStoreCode = signal('');

  priceDraft: number | null = null;

  // Du lieu nhan vien nhap
  newSku = '';
  newProductName = '';
  newCategoryId: number | null = null;
  newUnitName = 'Bottle';
  newBarcode = '';
  newBarcodeType = 'CODE128';
  newSellingPrice: number | null = null;

readonly searchTerm = signal('');
  readonly selectedCategory = signal('');
  readonly currentPage = signal(1);
  readonly pageSize = 25;

  // Nguong canh bao tren giao dien, chua luu Backend
  readonly lowStockThreshold = 10;

  readonly categories = computed(() =>
    [...new Set(this.products().map((p) => p.categoryName))].sort(),
  );

  readonly filteredProducts = computed(() => {
    const keyword = this.searchTerm().trim().toLowerCase();
    const category = this.selectedCategory();

    return this.products().filter((product) => {
      const matchesKeyword =
        !keyword ||
        product.productName.toLowerCase().includes(keyword) ||
        product.sku.toLowerCase().includes(keyword) ||
        (product.primaryBarcode ?? '').toLowerCase().includes(keyword) ||
        product.categoryName.toLowerCase().includes(keyword);

      const matchesCategory = !category || product.categoryName === category;

      return matchesKeyword && matchesCategory;
    });
  });

readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.filteredProducts().length / this.pageSize)),
  );

  readonly safeCurrentPage = computed(() =>
    Math.min(this.currentPage(), this.totalPages()),
  );

  readonly paginatedProducts = computed(() => {
    const start = (this.safeCurrentPage() - 1) * this.pageSize;
    return this.filteredProducts().slice(start, start + this.pageSize);
  });

  updateSearchTerm(value: string): void {
    this.searchTerm.set(value);
    this.currentPage.set(1);
  }

  updateSelectedCategory(value: string): void {
    this.selectedCategory.set(value);
    this.currentPage.set(1);
  }

  goToPage(page: number): void {
    const clamped = Math.min(Math.max(1, page), this.totalPages());
    this.currentPage.set(clamped);
  }

  readonly totalProducts = computed(() => this.products().length);

  readonly outOfStockCount = computed(
    () => this.products().filter((p) => p.quantityOnHand <= 0).length,
  );

  readonly lowStockCount = computed(
    () =>
      this.products().filter(
        (p) => p.quantityOnHand > 0 && p.quantityOnHand <= this.lowStockThreshold,
      ).length,
  );

  ngOnInit(): void {
    this.loadPendingReceipt();

    if (this.pendingReceipt()) {
      this.receiptOutcomeUnknown.set(true);
    }

    this.loadProducts();
    this.loadCategories();
  }

  loadProducts(): void {
    if (this.loading()) return;

    const store = this.storeCode();

    this.loading.set(true);
    this.errorMessage.set('');

    const url = `${API_BASE_URL}/api/stores/` + `${encodeURIComponent(store)}/products`;

    this.http.get<ProductInventoryDto[]>(url).subscribe({
      next: (data) => {
        this.loading.set(false);

        if (this.storeCode() !== store) return;

        this.products.set(data);

        // Dong bo du lieu san pham dang mo in tem theo cua hang / gia moi nhat
        const currentLabelProduct = this.labelProduct();
        if (currentLabelProduct) {
          const refreshed = data.find(
            (p) => p.productId === currentLabelProduct.productId,
          );

          if (
            !refreshed ||
            !refreshed.primaryBarcode?.trim() ||
            !this.hasValidSellingPrice(refreshed.sellingPrice)
          ) {
            this.labelProduct.set(null);
            this.labelPreviewOpen.set(false);
            this.labelError.set('');
          } else {
            this.labelProduct.set(refreshed);
          }
        }

        // Bo loc danh muc khong con ton tai
        if (
          this.selectedCategory() &&
          !data.some((p) => p.categoryName === this.selectedCategory())
        ) {
          this.selectedCategory.set('');
        }
      },

      error: (error: HttpErrorResponse) => {
        this.loading.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.errorMessage.set(
          error.status === 403
            ? 'Bạn không có quyền xem sản phẩm.'
            : `Không thể tải sản phẩm (HTTP ${error.status}).`,
        );
      },
    });
  }

  openPriceEditor(product: ProductInventoryDto): void {
    if (this.priceBusy() || this.priceOutcomeUnknown()) {
      return;
    }

    this.priceEditingProduct.set(product);
    this.priceEditStoreCode.set(this.storeCode());

    this.priceDraft = product.sellingPrice;

    this.priceError.set('');
    this.priceSuccess.set('');
  }

  closePriceEditor(): void {
    if (this.priceBusy() || this.priceOutcomeUnknown()) {
      return;
    }

    this.priceEditingProduct.set(null);
    this.priceError.set('');
  }

  submitPriceUpdate(): void {
    if (this.priceBusy() || this.priceOutcomeUnknown()) {
      return;
    }

    const product = this.priceEditingProduct();
    const price = this.priceDraft;
    const store = this.priceEditStoreCode();

    this.priceError.set('');

    // Kiem tra product ton tai truoc
    if (!product) return;

    // Sau do moi truy cap thuoc tinh
    if (!product.priceRowVersion) {
      this.priceError.set(
        'Không có phiên bản giá bán. ' + 'Hãy tải lại dữ liệu trước khi chỉnh sửa.',
      );
      return;
    }

    if (this.storeCode() !== store) {
      this.priceError.set('Cửa hàng đã thay đổi. Hãy mở lại biểu mẫu.');
      return;
    }

    if (
      price === null ||
      !Number.isFinite(price) ||
      price <= 0 ||
      price > 99999999999999.9999 ||
      !/^\d+(\.\d{1,4})?$/.test(String(price))
    ) {
      this.priceError.set('Giá bán phải lớn hơn 0 và có tối đa 4 chữ số thập phân.');
      return;
    }

    if (price === product.sellingPrice) {
      this.priceError.set('Giá mới giống với giá hiện tại.');
      return;
    }

    const url =
      `${API_BASE_URL}/api/stores/` +
      `${encodeURIComponent(store)}/products/` +
      `${product.productId}/price`;

    this.priceBusy.set(true);

    this.http
      .put<void>(url, {
        sellingPrice: price,
        expectedPriceRowVersion: product.priceRowVersion,
      })
      .subscribe({
        next: () => {
          this.priceBusy.set(false);
          this.priceEditingProduct.set(null);

          this.priceSuccess.set(
            `Đã cập nhật giá ${product.productName} ` + `thành ${price} ${product.currencyCode}.`,
          );

          this.loadProducts();
        },

        error: (error: HttpErrorResponse) => {
          this.priceBusy.set(false);

          if (error.status === 401) {
            this.auth.logout();
            void this.router.navigateByUrl('/login');
            return;
          }

          if (error.status === 403) {
            this.priceError.set(
              'Bạn không có quyền sửa giá bán. ' + 'Cần quyền ADMIN hoặc MANAGER tại cửa hàng này.',
            );
            return;
          }

          if (error.status === 400) {
            this.priceError.set('Giá bán không hợp lệ.');
            return;
          }

          if (error.status === 404) {
            this.priceError.set('Không tìm thấy sản phẩm hoặc giá tại cửa hàng.');
            return;
          }

          if (error.status === 409) {
            this.priceError.set(
              'Giá bán đã xảy ra xung đột cập nhật. ' + 'Hãy tải lại dữ liệu trước khi chỉnh sửa.',
            );
            return;
          }

          // Khong tu dong gui lai PUT khi chua ro ket qua.
          this.priceOutcomeUnknown.set(true);

          this.priceError.set(
            'Chưa xác định được kết quả lưu giá. ' +
              'Hãy tải lại trang và kiểm tra giá thực tế ' +
              'trước khi thực hiện lần nữa.',
          );
        },
      });
  }

  openProductEditor(product: ProductInventoryDto): void {
    if (
      this.editBusy() ||
      this.createBusy() ||
      this.priceBusy() ||
      this.editOutcomeUnknown() ||
      this.createOutcomeUnknown() ||
      this.priceOutcomeUnknown()
    ) {
      return;
    }

    this.createFormOpen.set(false);
    this.priceEditingProduct.set(null);

    this.editProduct.set(product);
    this.editStoreCode.set(this.storeCode());

    // Giu nguyen danh muc hien tai
    this.editProductName = product.productName;
    this.editCategoryId = product.categoryId;
    this.editUnitName = product.unitName;

    this.editError.set('');
    this.editSuccess.set('');
  }

  closeProductEditor(): void {
    if (this.editBusy()) return;

    this.editProduct.set(null);
    this.editError.set('');
  }

  submitProductUpdate(): void {
    if (this.editBusy() || this.editOutcomeUnknown()) {
      return;
    }

    const product = this.editProduct();
    if (!product) return;

    const store = this.editStoreCode();
    const productName = this.editProductName.trim();
    const unitName = this.editUnitName.trim();
    const categoryId = this.editCategoryId;

    this.editError.set('');
    if (!product.productUpdatedAt) {
      this.editError.set(
        'Không có phiên bản thông tin sản phẩm. ' + 'Hãy tải lại dữ liệu trước khi chỉnh sửa.',
      );
      return;
    }

    if (!this.categoriesLoaded()) {
      this.editError.set('Danh mục chưa tải thành công. Hãy tải lại danh mục.');
      return;
    }

    if (!this.isCategoryAvailable(categoryId)) {
      this.editError.set(
        'Danh mục hiện tại không còn hoạt động. ' + 'Hãy chọn một danh mục hợp lệ.',
      );
      return;
    }

    if (this.storeCode() !== store) {
      this.editError.set('Cửa hàng đã thay đổi. Hãy mở lại biểu mẫu.');
      return;
    }

    if (!productName || productName.length > 200 || !unitName || unitName.length > 30) {
      this.editError.set('Tên sản phẩm hoặc đơn vị tính không hợp lệ.');
      return;
    }

    if (categoryId !== null && (!Number.isInteger(categoryId) || categoryId < 1)) {
      this.editError.set('Danh mục không hợp lệ.');
      return;
    }

    // Khong gui neu khong co thay doi
    if (
      productName === product.productName &&
      categoryId === product.categoryId &&
      unitName === product.unitName
    ) {
      this.editError.set('Thông tin chưa có thay đổi.');
      return;
    }

    const url =
      `${API_BASE_URL}/api/stores/` +
      `${encodeURIComponent(store)}/products/` +
      `${product.productId}`;

    this.editBusy.set(true);

    this.http
      .put<void>(url, {
        productName,
        categoryId,
        unitName,
        expectedProductUpdatedAt: product.productUpdatedAt,
      })
      .subscribe({
        next: () => {
          this.editBusy.set(false);
          this.editProduct.set(null);

          this.editSuccess.set(`Đã cập nhật sản phẩm ${product.sku} thành công.`);

          this.loadProducts();
        },

        error: (error: HttpErrorResponse) => {
          this.editBusy.set(false);

          if (error.status === 401) {
            this.auth.logout();
            void this.router.navigateByUrl('/login');
            return;
          }

          if (error.status === 403) {
            this.editError.set('Bạn không có quyền sửa thông tin sản phẩm.');
            return;
          }

          if (error.status === 400) {
            this.editError.set('Dữ liệu không hợp lệ. Hãy kiểm tra lại.');
            return;
          }

          if (error.status === 404) {
            this.editError.set('Không tìm thấy sản phẩm hoặc cửa hàng.');
            return;
          }

          if (error.status === 409) {
            this.editError.set('Dữ liệu xảy ra xung đột. ' + 'Hãy tải lại trước khi chỉnh sửa.');
            return;
          }

          // Loi mang/server: ket qua PUT co the chua ro
          this.editOutcomeUnknown.set(true);

          this.editError.set(
            'Chưa xác định được kết quả cập nhật. ' +
              'Hãy tải lại trang và kiểm tra dữ liệu ' +
              'trước khi thực hiện thao tác khác.',
          );
        },
      });
  }

clearFilters(): void {
    this.searchTerm.set('');
    this.selectedCategory.set('');
    this.currentPage.set(1);
  }

  loadCategories(): void {
    if (this.categoriesLoading()) return;

    const store = this.storeCode();

    this.categoriesLoading.set(true);
    this.categoriesLoaded.set(false);
    this.categoriesError.set('');

    const url = `${API_BASE_URL}/api/stores/` + `${encodeURIComponent(store)}/categories`;

    this.http.get<CategoryLookupDto[]>(url).subscribe({
      next: (categories) => {
        this.categoriesLoading.set(false);

        if (this.storeCode() !== store) return;

        this.categoryOptions.set(categories);
        this.categoriesLoaded.set(true);
      },

      error: (error: HttpErrorResponse) => {
        this.categoriesLoading.set(false);
        this.categoryOptions.set([]);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        this.categoriesError.set(`Không thể tải danh mục (HTTP ${error.status}).`);
      },
    });
  }

  isCategoryAvailable(categoryId: number | null): boolean {
    return categoryId === null || this.categoryOptions().some((c) => c.categoryId === categoryId);
  }

  openCreateForm(): void {
    if (this.createBusy()) return;

    this.createError.set('');
    this.createSuccess.set('');
    this.createFormOpen.set(true);
  }

  closeCreateForm(): void {
    if (this.createBusy() || this.createOutcomeUnknown()) {
      return;
    }

    this.createFormOpen.set(false);
    this.createError.set('');
  }

  resetCreateFields(): void {
    this.newSku = '';
    this.newProductName = '';
    this.newCategoryId = null;
    this.newUnitName = 'Bottle';
    this.newBarcode = '';
    this.newBarcodeType = 'CODE128';
    this.newSellingPrice = null;
  }

  submitCreateProduct(): void {
    if (this.createBusy() || this.createOutcomeUnknown()) {
      return;
    }

    this.createError.set('');

    if (!this.categoriesLoaded()) {
      this.createError.set('Danh mục chưa tải thành công. Hãy tải lại danh mục.');
      return;
    }

    if (!this.isCategoryAvailable(this.newCategoryId)) {
      this.createError.set('Danh mục được chọn không còn hợp lệ.');
      return;
    }

    this.createSuccess.set('');

    // 1. Chuan hoa du lieu nhap
    const sku = this.newSku.trim();
    const productName = this.newProductName.trim();
    const unitName = this.newUnitName.trim();
    const barcode = this.newBarcode.trim();
    const barcodeType = this.newBarcodeType.trim();

    const categoryId = this.newCategoryId;
    const sellingPrice = this.newSellingPrice;

    // 2. Kiem tra cac truong bat buoc
    if (
      !sku ||
      sku.length > 60 ||
      !productName ||
      productName.length > 200 ||
      !unitName ||
      unitName.length > 30
    ) {
      this.createError.set('Vui lòng nhập SKU, tên sản phẩm và đơn vị hợp lệ.');
      return;
    }

    // 3. Kiem tra CategoryId
    if (
      categoryId !== null &&
      (!Number.isInteger(categoryId) || categoryId < 1 || categoryId > 2147483647)
    ) {
      this.createError.set('ID danh mục phải là số nguyên dương.');
      return;
    }

   // 4. Kiem tra ma vach theo chuan loai (CODE128 / EAN13 / UPC)
    let normalizedBarcodeType: string | null = null;
    if (barcode) {
      if (barcode.length > 100 || !barcodeType || barcodeType.length > 30) {
        this.createError.set('Mã vạch hoặc loại mã vạch không hợp lệ.');
        return;
      }

      const barcodeCheck = validateBarcodeForPrint(barcode, barcodeType);
      if (!barcodeCheck.valid || !barcodeCheck.format) {
        this.createError.set(barcodeCheck.error);
        return;
      }

      normalizedBarcodeType = barcodeCheck.format;
    }

    // 5. Kiem tra gia ban
    if (
      sellingPrice === null ||
      !Number.isFinite(sellingPrice) ||
      sellingPrice <= 0 ||
      !/^\d+(\.\d{1,4})?$/.test(String(sellingPrice))
    ) {
      this.createError.set('Giá bán phải lớn hơn 0 và có tối đa 4 chữ số thập phân.');
      return;
    }

    // 6. Tao request phu hop voi Backend
    const request: CreateProductRequestDto = {
      sku,
      productName,
      categoryId,
      unitName,
      primaryBarcode: barcode || null,
      barcodeType: normalizedBarcodeType,
      sellingPrice,
    };

    const store = this.storeCode();

    const url = `${API_BASE_URL}/api/stores/` + `${encodeURIComponent(store)}/products`;

    this.createBusy.set(true);

    // 7. Gui POST tao san pham
    this.http.post<CreateProductResponseDto>(url, request).subscribe({
      next: (product) => {
        this.createBusy.set(false);

        if (product.storeCode.toUpperCase() !== store.toUpperCase() || product.sku !== sku) {
          this.createOutcomeUnknown.set(true);
          this.createError.set(
            'Phản hồi không khớp yêu cầu. ' + 'Hãy kiểm tra dữ liệu Backend trước khi thử lại.',
          );
          return;
        }

        this.createFormOpen.set(false);
        this.resetCreateFields();

        this.createSuccess.set(
          `Đã tạo sản phẩm #${product.productId} ` +
            `(${product.sku}) thành công. ` +
            'Sản phẩm chưa được nhập kho.',
        );

        // Lay lai danh sach hien tai
        this.loadProducts();
      },

      error: (error: HttpErrorResponse) => {
        this.createBusy.set(false);

        if (error.status === 401) {
          this.auth.logout();
          void this.router.navigateByUrl('/login');
          return;
        }

        if (error.status === 403) {
          this.createError.set(
            'Bạn không có quyền tạo sản phẩm. ' + 'Yêu cầu tài khoản ADMIN hoặc MANAGER.',
          );
          return;
        }

        if (error.status === 400) {
          this.createError.set(
            'Dữ liệu sản phẩm không hợp lệ. ' + 'Hãy kiểm tra lại các trường đã nhập.',
          );
          return;
        }

        if (error.status === 404) {
          this.createError.set('Không tìm thấy cửa hàng đang hoạt động.');
          return;
        }

        if (error.status === 409) {
          this.createError.set(
            'SKU, mã vạch hoặc dữ liệu duy nhất ' + 'đã tồn tại. Hãy kiểm tra lại.',
          );
          return;
        }

        // Loi mang / server: co the POST da commit
        this.createOutcomeUnknown.set(true);

        this.createError.set(
          'Chưa xác định được sản phẩm đã lưu hay chưa. ' +
            'Không gửi lại POST. Hãy kiểm tra SKU ' +
            'trong SQL Server trước.',
        );
      },
    });
  }
}
