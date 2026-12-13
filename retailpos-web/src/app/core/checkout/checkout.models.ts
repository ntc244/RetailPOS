
export interface CreateSaleItemRequestDto {
  productId: number;
  quantity: number;
}

export interface CreateSaleRequestDto {
  checkoutRequestId: string;
  items: CreateSaleItemRequestDto[];
  cashTendered: number;
  discountTotal?: number;
}

export interface CreateSaleItemResponseDto {
  productId: number;
  sku: string;
  productName: string;
  unitName: string;
  quantity: number;
  unitPrice: number;
  discountAmount: number;
  taxAmount: number;
  lineTotal: number;
}

export interface CreateSaleResponseDto {
  saleId: number;
  saleNumber: string;
  checkoutRequestId: string;

  storeCode: string;
  registerCode: string;
  cashierShiftId: number;

  currencyCode: string;
  soldAt: string;

  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  grandTotal: number;

  saleStatus: string;

  paymentMethod: string;
  paymentStatus: string;

  cashTendered: number;
  changeGiven: number;

  items: CreateSaleItemResponseDto[];
}

export interface PendingCashCheckout {
  storeCode: string;
  registerCode: string;
  cashierShiftId: number;

  // Chỉ phục vụ hiển thị giao diện
  displayTotal: number;
  currencyCode: string;

  // Nội dung yêu cầu phải giữ nguyên khi thử lại
  request: CreateSaleRequestDto;
}
