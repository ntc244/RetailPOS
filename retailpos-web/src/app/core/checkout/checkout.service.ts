import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';

import { CreateSaleRequestDto, CreateSaleResponseDto } from './checkout.models';

@Injectable({
  providedIn: 'root',
})
export class CheckoutService {
  private readonly http = inject(HttpClient);

  createCashSale(
    storeCode: string,
    registerCode: string,
    cashierShiftId: number,
    request: CreateSaleRequestDto,
  ): Observable<CreateSaleResponseDto> {
    const store = encodeURIComponent(storeCode);
    const register = encodeURIComponent(registerCode);

    const url =
      `${API_BASE_URL}/api/stores/${store}` +
      `/registers/${register}` +
      `/shifts/${cashierShiftId}/sales`;

    return this.http.post<CreateSaleResponseDto>(url, request);
  }

  // Tra cứu hóa đơn theo CheckoutRequestId
  getByCheckoutRequestId(
    storeCode: string,
    registerCode: string,
    cashierShiftId: number,
    checkoutRequestId: string,
  ): Observable<CreateSaleResponseDto> {
    const store = encodeURIComponent(storeCode);
    const register = encodeURIComponent(registerCode);
    const requestId = encodeURIComponent(checkoutRequestId);

    const url =
      `${API_BASE_URL}/api/stores/${store}` +
      `/registers/${register}` +
      `/shifts/${cashierShiftId}/sales` +
      `/by-request/${requestId}`;

    return this.http.get<CreateSaleResponseDto>(url);
  }
}
