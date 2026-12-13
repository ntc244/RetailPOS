import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';

export type StoreRoleCode = 'ADMIN' | 'MANAGER' | 'CASHIER';

export interface StoreUserDto {
  userId: number;
  userName: string;
  displayName: string;
  email: string | null;
  isActive: boolean;
  storeCode: string;
  roleCode: StoreRoleCode;
  roleName: string;
  assignedAt: string;
}

export interface CreateStoreUserRequest {
  userName: string;
  displayName: string;
  email?: string | null;
  password: string;
  roleCode: StoreRoleCode;
}

export interface UpdateStoreUserRequest {
  displayName: string;
  email?: string | null;
  roleCode: StoreRoleCode;
  isActive: boolean;
}

@Injectable({
  providedIn: 'root',
})
export class UserManagementService {
  private readonly http = inject(HttpClient);

  getUsers(storeCode: string): Observable<StoreUserDto[]> {
    const store = encodeURIComponent(storeCode);
    return this.http.get<StoreUserDto[]>(
      `${API_BASE_URL}/api/stores/${store}/users`
    );
  }

  createUser(
    storeCode: string,
    request: CreateStoreUserRequest
  ): Observable<StoreUserDto> {
    const store = encodeURIComponent(storeCode);
    return this.http.post<StoreUserDto>(
      `${API_BASE_URL}/api/stores/${store}/users`,
      request
    );
  }

  updateUser(
    storeCode: string,
    userId: number,
    request: UpdateStoreUserRequest
  ): Observable<StoreUserDto> {
    const store = encodeURIComponent(storeCode);
    return this.http.put<StoreUserDto>(
      `${API_BASE_URL}/api/stores/${store}/users/${userId}`,
      request
    );
  }
}