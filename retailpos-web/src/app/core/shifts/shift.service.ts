import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';

export interface CurrentCashierShiftDto {
  cashierShiftId: number;
  shiftNumber: string;
  registerCode: string;
  shiftStatus: string;
}

export interface ShiftReconciliationDto {
  cashierShiftId: number;
  shiftNumber: string;
  shiftStatus: string;
  storeCode: string;
  registerCode: string;
  currencyCode: string;

  openingCashAmount: number;
  cashSaleCount: number;
  cashSalesAmount: number;
  expectedCashAmount: number;
}
export interface CloseCashierShiftResponseDto {
  cashierShiftId: number;
  shiftNumber: string;
  storeCode: string;
  registerCode: string;
  closedByUserId: number;
  openingCashAmount: number;
  expectedCashAmount: number;
  countedCashAmount: number;
  differenceAmount: number;
  currencyCode: string;
  closedAt: string;
  shiftStatus: string;
}

@Injectable({
  providedIn: 'root',
})
export class ShiftService {
  private readonly http = inject(HttpClient);

  getCurrentShift(storeCode: string, registerCode: string): Observable<CurrentCashierShiftDto> {
    const store = encodeURIComponent(storeCode);
    const register = encodeURIComponent(registerCode);

    return this.http.get<CurrentCashierShiftDto>(
      `${API_BASE_URL}/api/stores/${store}/registers/${register}/shifts/current`,
    );
  }

  openShift(
    storeCode: string,
    registerCode: string,
    openingCashAmount: number,
  ): Observable<unknown> {
    const store = encodeURIComponent(storeCode);
    const register = encodeURIComponent(registerCode);

    return this.http.post<unknown>(
      `${API_BASE_URL}/api/stores/${store}` + `/registers/${register}/shifts/open`,
      {
        openingCashAmount,
      },
    );
  }

  getReconciliation(
    storeCode: string,
    registerCode: string,
    cashierShiftId: number,
  ): Observable<ShiftReconciliationDto> {
    const store = encodeURIComponent(storeCode);
    const register = encodeURIComponent(registerCode);

    const url =
      `${API_BASE_URL}/api/stores/${store}` +
      `/registers/${register}` +
      `/shifts/${cashierShiftId}/reconciliation`;

    return this.http.get<ShiftReconciliationDto>(url);
  }

  closeShift(
    storeCode: string,
    registerCode: string,
    cashierShiftId: number,
    countedCashAmount: number,
  ): Observable<CloseCashierShiftResponseDto> {
    const store = encodeURIComponent(storeCode);
    const register = encodeURIComponent(registerCode);

    const url =
      `${API_BASE_URL}/api/stores/${store}` +
      `/registers/${register}` +
      `/shifts/${cashierShiftId}/close`;

    return this.http.post<CloseCashierShiftResponseDto>(url, { countedCashAmount });
  }
}
