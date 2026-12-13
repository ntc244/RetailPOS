import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';

export interface StoreRegisterDto {
  registerId: number;
  storeCode: string;
  registerCode: string;
  registerName: string;
  isActive: boolean;
  hasOpenShift: boolean;
}

export interface CreateRegisterRequest {
  registerCode: string;
  registerName: string;
}

export interface UpdateRegisterRequest {
  registerName: string;
  isActive: boolean;
}

@Injectable({
  providedIn: 'root',
})
export class RegisterManagementService {
  private readonly http = inject(HttpClient);

  getRegisters(storeCode: string): Observable<StoreRegisterDto[]> {
    const store = encodeURIComponent(storeCode);
    return this.http.get<StoreRegisterDto[]>(
      `${API_BASE_URL}/api/stores/${store}/registers`
    );
  }

  createRegister(
    storeCode: string,
    request: CreateRegisterRequest
  ): Observable<StoreRegisterDto> {
    const store = encodeURIComponent(storeCode);
    return this.http.post<StoreRegisterDto>(
      `${API_BASE_URL}/api/stores/${store}/registers`,
      request
    );
  }

  updateRegister(
    storeCode: string,
    registerId: number,
    request: UpdateRegisterRequest
  ): Observable<StoreRegisterDto> {
    const store = encodeURIComponent(storeCode);
    return this.http.put<StoreRegisterDto>(
      `${API_BASE_URL}/api/stores/${store}/registers/${registerId}`,
      request
    );
  }
}