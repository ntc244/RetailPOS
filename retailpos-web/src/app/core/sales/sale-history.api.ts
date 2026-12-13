import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';

export interface SaleSummaryDto {
  saleId: number;
  saleNumber: string;
  storeCode: string;
  registerCode: string;
  cashierShiftId: number;
  soldAt: string;
  currencyCode: string;
  grandTotal: number;
  saleStatus: string;
}

export interface SaleHistoryPageDto {
  page: number;
  pageSize: number;
  totalCount: number;
  items: SaleSummaryDto[];
}

export interface SaleHistorySearchParams {
  page: number;
  pageSize: number;
  saleNumber?: string;
  registerCode?: string;
  cashierShiftId?: number;
  fromDate?: string;
  toDate?: string;
}

export interface SaleDetailItemDto {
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

export interface SalePaymentDetailDto {
  paymentId: number;
  paymentMethod: string;
  amount: number;
  paymentStatus: string;
  cashTendered: number | null;
  changeGiven: number | null;
  referenceNumber: string | null;
  confirmedAt: string | null;
}

export interface SaleDetailDto extends SaleSummaryDto {
  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  items: SaleDetailItemDto[];
  payments: SalePaymentDetailDto[];
}

export interface VoidSaleRequestDto {
  reason?: string | null;
}

export interface VoidSaleResponseDto {
  saleId: number;
  saleNumber: string;
  storeCode: string;
  saleStatus: string;
  voidReason: string | null;
  voidedAt: string | null;
  voidedByUserId: number | null;
  restockedTotalQuantity: number;
}

export interface RefundSaleItemRequestDto {
  saleItemId: number;
  quantity: number;
}

export interface RefundSaleRequestDto {
  refundRequestId?: string;
  reason?: string | null;
  items: RefundSaleItemRequestDto[];
}

export interface RefundSaleResponseDto {
  saleId: number;
  saleNumber: string;
  storeCode: string;
  saleStatus: string;
  refundedAmount: number;
  restockedTotalQuantity: number;
  refundedAt: string;
  refundedByUserId: number;
}

@Injectable({
  providedIn: 'root',
})
export class SaleHistoryApi {
  private readonly http = inject(HttpClient);

  search(storeCode: string, query: SaleHistorySearchParams): Observable<SaleHistoryPageDto> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));

    if (query.saleNumber) {
      params = params.set('saleNumber', query.saleNumber);
    }

    if (query.registerCode) {
      params = params.set('registerCode', query.registerCode);
    }

    if (query.cashierShiftId !== undefined) {
      params = params.set('cashierShiftId', String(query.cashierShiftId));
    }

    if (query.fromDate) {
      params = params.set('fromDate', query.fromDate);
    }

    if (query.toDate) {
      params = params.set('toDate', query.toDate);
    }

    const store = encodeURIComponent(storeCode);

    return this.http.get<SaleHistoryPageDto>(`${API_BASE_URL}/api/stores/${store}/sales/search`, {
      params,
    });
  }

  // Lấy chi tiết hóa đơn đã tồn tại
  getDetail(storeCode: string, saleId: number): Observable<SaleDetailDto> {
    const store = encodeURIComponent(storeCode);
    const url = `${API_BASE_URL}/api/stores/${store}/sales/${saleId}`;

    return this.http.get<SaleDetailDto>(url);
  }

  // Hủy hóa đơn (chỉ ADMIN / MANAGER)
  voidSale(
    storeCode: string,
    saleId: number,
    request: VoidSaleRequestDto = {}
  ): Observable<VoidSaleResponseDto> {
    const store = encodeURIComponent(storeCode);
    const url = `${API_BASE_URL}/api/stores/${store}/sales/${saleId}/void`;

    return this.http.post<VoidSaleResponseDto>(url, request);
  }

  // Hoàn trả hóa đơn kèm mã chống trùng refundRequestId
  refundSale(
    storeCode: string,
    saleId: number,
    request: RefundSaleRequestDto
  ): Observable<RefundSaleResponseDto> {
    const store = encodeURIComponent(storeCode);
    const url = `${API_BASE_URL}/api/stores/${store}/sales/${saleId}/refund`;
    const payload: RefundSaleRequestDto = {
      ...request,
      refundRequestId: request.refundRequestId ?? crypto.randomUUID()
    };

    return this.http.post<RefundSaleResponseDto>(url, payload);
  }
}